using System.Collections;
using System.Collections.Generic;
using LookBusy.Player;
using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>
    /// "You're fired!" Plays on every machine when the host fires someone:
    ///  1. The fired player gets a jumpscare (the boss's face fills the screen with a blast of noise).
    ///  2. The front doors burst open and a ragdoll of them flies out onto the lawn, followed by a
    ///     cardboard box of their desk stuff. The fired player watches it from a camera outside.
    ///  3. They're placed on the lawn, where they stay for the rest of the round.
    ///
    /// The ragdoll and box are local physics only (each machine simulates its own copy). That's the
    /// tech-stack decision: good enough for comedy, no network cost.
    /// </summary>
    public sealed class FiringSequence : MonoBehaviour
    {
        public const float JumpscareSeconds = 0.9f;
        public const float FlightSeconds = 3.2f;

        /// <summary>The local player is in the jumpscare right now (GameHud draws the face).</summary>
        public static float JumpscareUntil { get; private set; }
        public static Color JumpscareColor { get; private set; } = Color.white;

        private static FiringSequence _runner;

        public static void Play(PlayerState target, PlayerState boss)
        {
            if (target == null) return;
            if (_runner == null)
            {
                GameObject go = new GameObject("FiringSequence");
                _runner = go.AddComponent<FiringSequence>();
            }
            _runner.StartCoroutine(_runner.Run(target, boss));
        }

        private IEnumerator Run(PlayerState target, PlayerState boss)
        {
            bool isMe = target.IsOwner;
            Color targetColor = target.Identity != null ? target.Identity.Color : Color.white;

            if (isMe)
            {
                JumpscareColor = boss != null && boss.Identity != null ? boss.Identity.Color : new Color(0.55f, 0.27f, 0.22f);
                JumpscareUntil = Time.unscaledTime + JumpscareSeconds;
                ProceduralAudio.PlayUi(ProceduralAudio.Jumpscare, 1f);
                if (target.Motor != null) target.Motor.MovementEnabled = false;
                yield return new WaitForSeconds(JumpscareSeconds);
            }
            else
            {
                yield return new WaitForSeconds(0.3f);
            }

            // Hide the real character while their ragdoll double does the flying.
            List<Renderer> hidden = new List<Renderer>();
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; hidden.Add(r); }

            Transform launch = OfficePoints.FiredLaunchPoint();
            Transform landing = OfficePoints.FiredLandingZone();
            Vector3 start = launch != null ? launch.position : target.transform.position + Vector3.up;
            Vector3 dir = launch != null ? launch.forward : -Vector3.forward;

            // Doors burst open.
            StartCoroutine(SwingDoors(FlightSeconds));
            PlayAt(ProceduralAudio.DoorBang, start, 1f);

            GameObject ragdoll = MakeRagdoll(start, dir, targetColor);
            List<GameObject> junk = MakeBoxOfStuff(start - dir * 0.8f + Vector3.up * 0.3f, dir);

            Camera cutaway = null;
            if (isMe) cutaway = MakeCutawayCamera(ragdoll.transform, start, dir);

            yield return new WaitForSeconds(FlightSeconds);

            if (isMe && target.Motor != null && landing != null)
                target.Motor.Teleport(landing.position + new Vector3(Random.Range(-2f, 2f), 0.1f, Random.Range(-1f, 1f)), 180f);
            if (cutaway != null) Destroy(cutaway.gameObject);
            foreach (Renderer r in hidden) if (r != null) r.enabled = true;
            // The owner's own body stays shadow-only; PlayerMotor set that up and enabling keeps it.

            Destroy(ragdoll, 0.1f);
            foreach (GameObject j in junk) Destroy(j, 25f); // the box litters the lawn for a while
        }

        private static GameObject MakeRagdoll(Vector3 at, Vector3 dir, Color color)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "FiredRagdoll";
            body.transform.position = at;
            body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            body.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(70f, 0f, 0f);
            Tint(body, color);
            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(visor.GetComponent<Collider>());
            visor.transform.SetParent(body.transform, false);
            visor.transform.localPosition = new Vector3(0f, 0.75f, 0.45f);
            visor.transform.localScale = new Vector3(0.7f, 0.15f, 0.15f);
            Tint(visor, new Color(0.15f, 0.16f, 0.18f));

            Rigidbody rb = body.AddComponent<Rigidbody>();
            rb.mass = 70f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.AddForce(dir * 13f + Vector3.up * 3.5f, ForceMode.VelocityChange); // low enough to clear the door frame
            rb.AddTorque(new Vector3(Random.Range(-12f, 12f), Random.Range(-6f, 6f), Random.Range(-12f, 12f)), ForceMode.VelocityChange);
            return body;
        }

        private static List<GameObject> MakeBoxOfStuff(Vector3 at, Vector3 dir)
        {
            List<GameObject> list = new List<GameObject>();
            GameObject box = Prop(PrimitiveType.Cube, at, new Vector3(0.5f, 0.35f, 0.4f), new Color(0.72f, 0.55f, 0.35f), 3f);
            box.name = "BoxOfStuff";
            list.Add(box);
            Launch(box, dir * 11f + Vector3.up * 3f);
            // Mug, plant, framed photo, stapler...
            (PrimitiveType, Vector3, Color)[] items =
            {
                (PrimitiveType.Cylinder, new Vector3(0.12f, 0.08f, 0.12f), new Color(0.9f, 0.9f, 0.85f)),
                (PrimitiveType.Sphere, new Vector3(0.2f, 0.2f, 0.2f), new Color(0.3f, 0.62f, 0.32f)),
                (PrimitiveType.Cube, new Vector3(0.22f, 0.16f, 0.03f), new Color(0.2f, 0.2f, 0.25f)),
                (PrimitiveType.Cube, new Vector3(0.18f, 0.06f, 0.06f), new Color(0.85f, 0.2f, 0.2f)),
            };
            foreach ((PrimitiveType shape, Vector3 size, Color c) in items)
            {
                GameObject item = Prop(shape, at + Random.insideUnitSphere * 0.2f + Vector3.up * 0.3f, size, c, 0.4f);
                list.Add(item);
                Launch(item, dir * Random.Range(8f, 12f) + Vector3.up * Random.Range(2.5f, 4f) + Random.insideUnitSphere * 1.5f);
            }
            return list;
        }

        private static GameObject Prop(PrimitiveType shape, Vector3 at, Vector3 scale, Color color, float mass)
        {
            GameObject go = GameObject.CreatePrimitive(shape);
            go.transform.position = at;
            go.transform.localScale = scale;
            go.transform.rotation = Random.rotation;
            Tint(go, color);
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            return go;
        }

        private static void Launch(GameObject go, Vector3 velocity)
        {
            Rigidbody rb = go.GetComponent<Rigidbody>();
            rb.AddForce(velocity, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 10f, ForceMode.VelocityChange);
        }

        private static void Tint(GameObject go, Color color)
        {
            Renderer r = go.GetComponent<Renderer>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Material m = new Material(lit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            r.material = m;
        }

        /// <summary>A camera out on the lawn, watching the doors and following the flying ragdoll.</summary>
        private static Camera MakeCutawayCamera(Transform follow, Vector3 door, Vector3 dir)
        {
            GameObject go = new GameObject("FiredCutawayCam");
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            go.transform.position = door + dir * 7f + side * 5f + Vector3.up * 2.2f;
            go.transform.rotation = Quaternion.LookRotation(door - go.transform.position);
            Camera cam = go.AddComponent<Camera>();
            cam.depth = 50f; // draw over the player's camera
            cam.fieldOfView = 60f;
            go.AddComponent<CutawayFollow>().Target = follow;
            return cam;
        }

        private static IEnumerator SwingDoors(float holdOpen)
        {
            GameObject door = GameObject.Find("FrontDoor");
            if (door == null) yield break;
            Transform left = door.transform.Find("LeftPanel");
            Transform right = door.transform.Find("RightPanel");
            List<Collider> cols = new List<Collider>(door.GetComponentsInChildren<Collider>());
            foreach (Collider c in cols) c.enabled = false;

            // Bang open (outward = away from the office), hold, then swing shut.
            yield return Swing(left, right, 0f, 100f, 0.12f);
            yield return new WaitForSeconds(holdOpen);
            yield return Swing(left, right, 100f, 0f, 0.6f);
            foreach (Collider c in cols) if (c != null) c.enabled = true;
        }

        private static IEnumerator Swing(Transform left, Transform right, float from, float to, float seconds)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float a = Mathf.Lerp(from, to, t);
                if (left != null) left.localRotation = Quaternion.Euler(0f, a, 0f);
                if (right != null) right.localRotation = Quaternion.Euler(0f, -a, 0f);
                yield return null;
            }
            if (left != null) left.localRotation = Quaternion.Euler(0f, to, 0f);
            if (right != null) right.localRotation = Quaternion.Euler(0f, -to, 0f);
        }

        private static void PlayAt(AudioClip clip, Vector3 at, float volume)
        {
            AudioSource.PlayClipAtPoint(clip, at, volume);
        }
    }

    /// <summary>Keeps the cutaway camera pointed at the flying ragdoll.</summary>
    public sealed class CutawayFollow : MonoBehaviour
    {
        public Transform Target;

        private void LateUpdate()
        {
            if (Target == null) return;
            Quaternion look = Quaternion.LookRotation(Target.position - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 10f * Time.deltaTime);
        }
    }
}
