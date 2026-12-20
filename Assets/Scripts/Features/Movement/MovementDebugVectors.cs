using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace MushroomSurvival
{
    /// <summary>
    /// Draws the vectors the movement code works with, so the sliding along floors and walls can be seen:
    /// red = the Rigidbody velocity, purple = the floor and wall normals, orange = the sliding vectors.
    /// It only reads values the movement code already computed (<see cref="GroundMovement"/>,
    /// <see cref="WallContactResponse"/>, the Rigidbody) and changes nothing. Off by default (tick "Draw Vectors" in the
    /// Inspector). Everything but the (empty) component is compiled only in the editor and in development builds, so a
    /// release build neither runs nor contains the drawing code. In the editor the arrows are Gizmos (Scene view, and
    /// Game view with its Gizmos toggle) and also Debug.DrawRay; in a development player they are drawn with GL.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MovementDebugVectors : MonoBehaviour
    {
        [SerializeField] private bool drawVectors;
        [Tooltip("Draw only the player this machine owns. Off: also draw the remote players (velocity only).")]
        [SerializeField] private bool ownerOnly = true;
        [Tooltip("With Owner Only off: draw the velocity of remote players (red).")]
        [SerializeField] private bool remoteVelocity = true;
        [Tooltip("World units drawn per unit of velocity. Normals and the wall slide direction are drawn this long.")]
        [SerializeField, Min(0.01f)] private float lengthScale = 0.5f;
        [SerializeField] private Color velocityColor = Color.red;
        [SerializeField] private Color normalColor = new(0.6f, 0.2f, 0.9f);
        [SerializeField] private Color slideColor = new(1f, 0.5f, 0f);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private struct Arrow
        {
            public Vector3 From;
            public Vector3 Vector;
            public Color Color;
        }

        private const float HeadLength = 0.15f;

        private readonly List<Arrow> arrows = new(8);
        private Rigidbody body;
        private GroundMovement ground;
        private WallContactResponse walls;
        private NetworkObject networkObject;
        private CapsuleCollider capsule;
        private Vector3 lastPosition;
        private bool hasLastPosition;
#if !UNITY_EDITOR
        private Material lineMaterial;
#endif

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            ground = GetComponent<GroundMovement>();
            walls = GetComponent<WallContactResponse>();
            networkObject = GetComponent<NetworkObject>();
            capsule = GetComponent<CapsuleCollider>();
        }

#if !UNITY_EDITOR
        private void OnEnable()
        {
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader != null)
                lineMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            if (lineMaterial != null)
                Destroy(lineMaterial);
        }
#endif

        // Fixed step: the values read here are the ones the movement code produced in its last FixedUpdate.
        private void FixedUpdate()
        {
            arrows.Clear();
            if (!drawVectors || body == null)
                return;

            bool owned = networkObject == null || !networkObject.IsSpawned || networkObject.IsOwner;
            if (!owned && ownerOnly)
                return;

            var center = body.worldCenterOfMass;
            if (owned)
            {
                Add(center, body.linearVelocity, velocityColor);
                if (ground != null && ground.Contact.Found)
                {
                    var feet = capsule != null ? new Vector3(center.x, capsule.bounds.min.y, center.z) : center;
                    Add(feet, ground.Contact.Normal / lengthScale, normalColor);
                    Add(center, ground.LastSlideVelocity, slideColor);
                }
                if (walls != null)
                {
                    foreach (var normal in walls.LastWallNormals)
                        Add(center, normal / lengthScale, normalColor);
                    if (walls.LastWallNormals.Count > 0 && walls.LastSlideForce.sqrMagnitude > 1e-6f)
                        Add(center, walls.LastSlideForce.normalized / lengthScale, slideColor);
                }
            }
            else if (remoteVelocity)
            {
                // A remote body is moved by the network transform, so its Rigidbody has no velocity of its own.
                var velocity = body.isKinematic ? ObservedVelocity() : body.linearVelocity;
                Add(center, velocity, velocityColor);
            }
            lastPosition = body.position;
            hasLastPosition = true;
            foreach (var arrow in arrows)
                Debug.DrawRay(arrow.From, arrow.Vector, arrow.Color, Time.fixedDeltaTime);
        }

        private Vector3 ObservedVelocity()
        {
            return hasLastPosition ? (body.position - lastPosition) / Time.fixedDeltaTime : Vector3.zero;
        }

        // The vector is in the units of its meaning (velocity: m/s); lengthScale turns it into world units.
        private void Add(Vector3 from, Vector3 vector, Color color)
        {
            if (vector.sqrMagnitude > 1e-6f)
                arrows.Add(new Arrow { From = from, Vector = vector * lengthScale, Color = color });
        }

        private void OnDrawGizmos()
        {
            if (!drawVectors)
                return;

            foreach (var arrow in arrows)
            {
                Gizmos.color = arrow.Color;
                Segments(arrow, (a, b) => Gizmos.DrawLine(a, b));
            }
        }

#if !UNITY_EDITOR
        private void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!drawVectors || lineMaterial == null || arrows.Count == 0 || camera.cameraType != CameraType.Game)
                return;

            lineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.LINES);
            foreach (var arrow in arrows)
            {
                GL.Color(arrow.Color);
                Segments(arrow, (a, b) =>
                {
                    GL.Vertex(a);
                    GL.Vertex(b);
                });
            }
            GL.End();
            GL.PopMatrix();
        }
#endif

        private static void Segments(Arrow arrow, System.Action<Vector3, Vector3> line)
        {
            var tip = arrow.From + arrow.Vector;
            line(arrow.From, tip);
            float length = arrow.Vector.magnitude;
            var back = -arrow.Vector / length * Mathf.Min(HeadLength, length * 0.5f);
            var side = Vector3.Cross(arrow.Vector, Vector3.up);
            if (side.sqrMagnitude < 1e-8f)
                side = Vector3.Cross(arrow.Vector, Vector3.right);
            side = side.normalized * back.magnitude * 0.5f;
            line(tip, tip + back + side);
            line(tip, tip + back - side);
        }
#endif
    }
}
