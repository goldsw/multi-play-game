using System.Collections.Generic;
using UnityEngine;

namespace MushroomSurvival
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class WallContactResponse : MonoBehaviour
    {
        private readonly List<Vector3> wallNormals = new(4);
        private Rigidbody body;
        private GroundMovement ground;

        public Vector3 LastReactionForce { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private readonly List<Vector3> lastWallNormals = new(4);

        /// <summary>Debug only: the wall normals that <see cref="ApplyReaction"/> used in the last physics step.</summary>
        public IReadOnlyList<Vector3> LastWallNormals => lastWallNormals;

        /// <summary>Debug only: the movement force left after the wall normals were projected out (the sliding force).</summary>
        public Vector3 LastSlideForce { get; private set; }
#endif

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            ground = GetComponent<GroundMovement>();
        }

        private void OnCollisionEnter(Collision collision) => RecordContacts(collision);
        private void OnCollisionStay(Collision collision) => RecordContacts(collision);

        private void RecordContacts(Collision collision)
        {
            if (body.isKinematic || collision.rigidbody != null)
                return;

            // Anything the ground layer does not walk on is a wall: a face steeper than the maximum slope, too.
            float floorNormalY = ground != null && ground.Settings != null ? ground.Settings.WalkableNormalY : 0.1f;
            for (int index = 0; index < collision.contactCount; index++)
            {
                var contact = collision.GetContact(index);
                var horizontal = new Vector3(contact.normal.x, 0f, contact.normal.z);
                if (contact.normal.y >= floorNormalY || contact.normal.y < -0.1f || horizontal.sqrMagnitude < 1e-4f)
                    continue;

                var normal = horizontal.normalized;
                if (Vector3.Dot(body.worldCenterOfMass - contact.point, normal) < 0f)
                    normal = -normal;

                bool known = false;
                foreach (var previous in wallNormals)
                {
                    if (Vector3.Dot(previous, normal) > 0.999f)
                    {
                        known = true;
                        break;
                    }
                }
                if (!known)
                    wallNormals.Add(normal);
            }
        }

        public void ApplyReaction(Vector3 movementForce)
        {
            var allowedForce = movementForce;
            foreach (var normal in wallNormals)
            {
                float intoWall = Vector3.Dot(allowedForce, normal);
                if (intoWall < 0f)
                    allowedForce -= intoWall * normal;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            lastWallNormals.Clear();
            lastWallNormals.AddRange(wallNormals);
            LastSlideForce = allowedForce;
#endif
            wallNormals.Clear();
            LastReactionForce = allowedForce - movementForce;
            body.AddForce(LastReactionForce, ForceMode.Force);
        }

        public void ClearContacts()
        {
            wallNormals.Clear();
            LastReactionForce = Vector3.zero;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            lastWallNormals.Clear();
            LastSlideForce = Vector3.zero;
#endif
        }

        private void OnDisable() => ClearContacts();
    }
}
