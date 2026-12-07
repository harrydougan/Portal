
using System.Collections.Generic;
using System.Collections;
using UnityEngine;

namespace PRTL
{
    public class PortalTeleporter : MonoBehaviour
    {
        [Tooltip("The destination portal exit point")]
        public Transform reciever;
        public Transform traveller;
        public Transform player;

        [Tooltip("The collider of the wall/floor this portal is attached to")]
        public Collider surfaceCollider;

        public void SetSurfaceCollider(Collider newSurface)
        {
            if (surfaceCollider != null)
            {
                foreach (var col in overlappingColliders)
                {
                    if (col != null)
                        Physics.IgnoreCollision(col, surfaceCollider, false);
                }
            }

            surfaceCollider = newSurface;

            if (surfaceCollider != null)
            {
                foreach (var col in overlappingColliders)
                {
                    if (col != null)
                        Physics.IgnoreCollision(col, surfaceCollider, true);
                }
            }
        }

        // Track all overlapping objects currently inside this portal trigger
        private readonly HashSet<Collider> overlappingColliders = new HashSet<Collider>();


        void Update()
        {


            if (overlappingColliders.Count == 0 || reciever == null)
                return;

            // Copy to a temporary list to allow safe removal while iterating
            var collidersToCheck = new List<Collider>(overlappingColliders);

            foreach (var col in collidersToCheck)
            {
                if (col == null)
                {
                    overlappingColliders.Remove(col);
                    continue;
                }

                Transform targetTransform = col.transform;
                Vector3 portalToTarget = targetTransform.position - transform.position;
                float dotProduct = Vector3.Dot(transform.up, portalToTarget);

                // Target crossed the portal threshold plane
                if (dotProduct < 0f)
                {
                    TeleportObject(targetTransform, portalToTarget, col);
                    overlappingColliders.Remove(col);
                }


            }
        }

        private void TeleportObject(Transform target, Vector3 portalToTarget, Collider targetCol)
        {
            //Define usefull quanties relating the two portals, these should really be above but I can't figure out how to make
            //Them accessible!
            Quaternion halfTurn = Quaternion.Euler(0, 0, 180);
            Quaternion relRotation = reciever.rotation * halfTurn * Quaternion.Inverse(transform.rotation);

            //Translate the object to the new portal using a local direction vector measured from the centre of poral to object

            Vector3 portalToObj = target.position - transform.position;
            portalToObj = relRotation * portalToObj;
            target.position = reciever.position + portalToObj;

            //Players and objects get treated differently; Player will always be sent upright and their movement is not RB, 
            //Objects will keep their orientation and use rb.linear and angular velocity
            // ONLY rotate the player and adjust FPMovement if the Player is the target
            if (target.CompareTag("Player"))
            {
      

                //Rotate the player to come out the second portal in the same orientation plus a 180 half turn around Y-axis
                //Quaternion multiplication goes right to left, inverse the first portals orientation to zero -> Perform mirror flip
                //Change to reciever portal Orientation

                target.rotation = relRotation * player.rotation;

                //This previous orientation might mean the player is not standing upright
                //This defines the final orientation we want which is upright and then passes it to the coroutine if needs be
                Quaternion sendUpright = Quaternion.FromToRotation(target.up, new Vector3(0, 1, 0));
                Quaternion upright = sendUpright * target.rotation;
                float uprightTime = 0.3f;

                //First check are we upright, if not DO it.
                //Need to check because you can't move the camera while uprighting so for flat portals it is unresponsive
                if (Vector3.Dot(target.up, new Vector3(0, 1, 0)) != 1)
                {
                    StartCoroutine(UprightRoutine(target.rotation, upright, target, uprightTime));
                }

                FPMovement fpMovement = target.GetComponent<FPMovement>();
                if (fpMovement != null)
                {
                    // Create new vector with both horizontal and vertical then apply transformations to that, much cleaner
                    Vector3 localHorizontalVelocity = fpMovement.HorizontalVelocity;
                    Vector3 localVerticalVelocity = fpMovement.VerticalVelocity;

                    Vector3 totalVelocity = localHorizontalVelocity + localVerticalVelocity;
                    totalVelocity = relRotation * totalVelocity;

                    //Cast back to silly format
                    fpMovement.HorizontalVelocity = new Vector3(totalVelocity.x, 0f, totalVelocity.z);
                    fpMovement.VerticalVelocity = new Vector3(0f, totalVelocity.y, 0f);
                }

                PlayerPickupDrop pickupDrop = target.GetComponent<PlayerPickupDrop>();
                
                if (pickupDrop != null && pickupDrop.GrabbedObject != null) //Checks if player is currently carrying object as they teleport
                {
                    pickupDrop.GrabbedObject.OnPlayerTeleported(); //Tells our carried oject that player has also teleported and clears activePortal
                }
            }


            //Handle thrown objects / travellers separately
            else if (target.CompareTag("Traveller"))
            {


                // Rotate the thrown object itself (if desired)
                target.rotation = relRotation * target.rotation;

                Rigidbody rb = target.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = relRotation * rb.linearVelocity;

                    //Going to Local coordinates applying the transform and then inverting back to world works just 
                    //As well as using relative Rotation transforms, dealers choice really
                    //The transform method is more general IMO because the former falls apart when the portals local coords are weird
                    //Below is using local everything else is transforms
                    Vector3 localAngular = transform.InverseTransformDirection(rb.angularVelocity);
                    localAngular = Quaternion.Euler(0, 0, 180) * localAngular;
                    rb.angularVelocity = reciever.TransformDirection(localAngular);
                }

                ObjectGrabbable grabbable = target.GetComponent<ObjectGrabbable>(); //Check if Traveller object is grabbable item
                if (grabbable != null)
                {
                    grabbable.NotifyTeleported(this);//Pass reference so ObjectGrabbable knows which portal to project grab point through until player follows
                }
            }

            // Re-enable collision with the entry portal's surface immediately
            if (surfaceCollider != null && targetCol != null)
            {
                Physics.IgnoreCollision(targetCol, surfaceCollider, false);
            }

            // Immediately ignore the exit (reciever) portal's surface so you don't snag on arrival
            if (reciever != null && targetCol != null)
            {
                PortalTeleporter receiverTeleporter = reciever.GetComponentInChildren<PortalTeleporter>();
                if (receiverTeleporter != null && receiverTeleporter.surfaceCollider != null)
                {
                    Physics.IgnoreCollision(targetCol, receiverTeleporter.surfaceCollider, true);
                }
            }

            // Inform Unity's physics engine of manual position/rotation changes
            Physics.SyncTransforms();
        }


        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                overlappingColliders.Add(other);

                FPController fpController = other.GetComponentInParent<FPController>();
                if (fpController != null)
                    fpController.EnterPortal();

                if (surfaceCollider != null)
                    Physics.IgnoreCollision(other, surfaceCollider, true);
            }
            else if (other.CompareTag("Traveller"))
            {
                overlappingColliders.Add(other);

                if (surfaceCollider != null)
                    Physics.IgnoreCollision(other, surfaceCollider, true);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                overlappingColliders.Remove(other);

                FPController fpController = other.GetComponentInParent<FPController>();
                if (fpController != null)
                    fpController.ExitPortal();

                if (surfaceCollider != null)
                    Physics.IgnoreCollision(other, surfaceCollider, false);
            }
            else if (other.CompareTag("Traveller"))
            {
                overlappingColliders.Remove(other);

                if (surfaceCollider != null)
                    Physics.IgnoreCollision(other, surfaceCollider, false);
            }
        }


        //Handles rotation of player camera when going coming out of an off angle portal.
        private IEnumerator UprightRoutine(Quaternion inital, Quaternion final, Transform playerTransform, float duration)
        {
            if (duration > 0f)
            {
                float startTime = Time.time; //Time transition starts
                float endTime = startTime + duration; //How long we want transition to take. Length = duration
                yield return null;
                while (Time.time < endTime)
                {
                    float progress = (Time.time - startTime) / duration; 
                    // progress will equal 0 at startTime, 1 at endTime.
                    playerTransform.rotation = Quaternion.Slerp(inital, final, progress); // 0 - 1
                    yield return null;
                }
            }
            playerTransform.rotation = final;
        }

    }
}