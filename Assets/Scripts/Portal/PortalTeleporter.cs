
using System.Collections.Generic;
using System.Collections;
using UnityEngine;

namespace PRTL
{
    public class PortalTeleporter : MonoBehaviour
    {
        [Tooltip("The destination portal exit point")]
        public Transform reciever;
        public Transform player;

        [Tooltip("The collider of the wall/floor this portal is attached to")]
        public Collider surfaceCollider;
        
        // Track all overlapping objects currently inside this portal trigger
        private readonly HashSet<Collider> overlappingColliders = new HashSet<Collider>();
        
        //Made this available up here as initially intended so can be used more freely across script
        //Calculates the rotation delta between entry and exit portals
        private Quaternion RelativeRotation
        {
            get
            {
                Quaternion halfTurn = Quaternion.Euler(0, 0, 180); //180 z axis flip so entering the front of one portal lets you exit the front of the other
                //Undo entry rotation -> apply 180 flip -> apply reciever rotation
                return reciever.rotation * halfTurn * Quaternion.Inverse(transform.rotation); 
            }
        }
        
        //Called when portal is placed onto new surface(wall/ground/ceiling)
        public void SetSurfaceCollider(Collider newSurface)
        {
            ToggleSurfaceCollisions(surfaceCollider, false); //Re-enable physics collisions with old surface for any object mid portal
            surfaceCollider = newSurface; //Stores collider
            ToggleSurfaceCollisions(surfaceCollider, true); //Disable physics collisions with new surface so overlapping objects dont hit wall behind portal
        }

        private void ToggleSurfaceCollisions(Collider surface, bool ignore) // Toggle collision ignoring between surface and all objects inside trigger
        {
            if (surface == null) return;

            foreach (var col in overlappingColliders)
            {
                if (col != null)
                {
                    Physics.IgnoreCollision(surface, col, ignore);
                }
            }
        }
        
        void Update()
        {
            if (overlappingColliders.Count == 0 || reciever == null) //Skip frame if nothing is inside trigger or portal is not linked
                return;

            //Copy to a temporary list to allow safe removal while iterating
            var collidersToCheck = new List<Collider>(overlappingColliders);

            foreach (var col in collidersToCheck)
            {
                //Clean up if an object was destroyed whilst in trigger
                if (col == null)
                {
                    overlappingColliders.Remove(col);
                    continue;
                }

                Transform targetTransform = col.transform; 
                Vector3 portalToTarget = targetTransform.position - transform.position; //Vector pointing from portals centre to objects centre
                float dotProduct = Vector3.Dot(transform.up, portalToTarget); //Project that vector onto portals forward normal

                // Target crossed the portal threshold plane (moved from front + to - behind)
                if (dotProduct < 0f)
                {
                    TeleportObject(targetTransform, portalToTarget, col);
                    overlappingColliders.Remove(col);
                }
            }
        }

        private void TeleportObject(Transform target, Vector3 portalToTarget, Collider targetCol)
        {
            Quaternion relRotation = RelativeRotation; //Pull in our RelRotation calculation

            //Translate the object to the new portal using a local direction vector measured from the centre of poral to object
            Vector3 rotatedOffset = relRotation * portalToTarget;
            //Places the object at the exit portals position + rotated local offset
            target.position = reciever.position + rotatedOffset;

            //Players and objects get treated differently; Player will always be sent upright and their movement is not RB, 
            //Objects will keep their orientation and use rb.linear and angular velocity
            if (target.CompareTag("Player"))
            {
                TeleportPlayer(target, relRotation);
            }
            else if (target.CompareTag("Traveller"))
            {
                TeleportTraveller(target, relRotation);
            }
            
            //Re-enable collision with the entry portals surface immediately
            if (surfaceCollider != null && targetCol != null)
            {
                Physics.IgnoreCollision(targetCol, surfaceCollider, false);
            }

            //Immediately ignore the exit (reciever) portal's surface so you don't snag on arrival
            if (reciever != null && targetCol != null)
            {
                PortalTeleporter receiverTeleporter = reciever.GetComponentInChildren<PortalTeleporter>();
                if (receiverTeleporter != null && receiverTeleporter.surfaceCollider != null)
                {
                    Physics.IgnoreCollision(targetCol, receiverTeleporter.surfaceCollider, true);
                }
            }

            // Inform Unity's physics engine of manual position/rotation changes (avoids 1-frame desync)
            Physics.SyncTransforms();
        }

        private void TeleportPlayer(Transform target, Quaternion relRotation)
        {
            //Rotate the player to come out the second portal in the same orientation plus a 180 half turn around Y-axis
            //Quaternion multiplication goes right to left, inverse the first portals orientation to zero -> Perform mirror flip -> Change to reciever portal Orientation
            target.rotation = relRotation * player.rotation;

            //This previous orientation might mean the player is not standing upright
            //This defines the final orientation we want which is upright and then passes it to the coroutine if needs be
            Quaternion sendUpright = Quaternion.FromToRotation(target.up, new Vector3(0, 1, 0));
            Quaternion upright = sendUpright * target.rotation;
            float uprightTime = 0.3f;

            //First check are we upright, if not DO it.
            //Need to check because you can't move the camera while uprighting so for flat portals it is unresponsive
            if (Vector3.Dot(target.up, Vector3.up) < 0.999f)
            {
                StartCoroutine(UprightRoutine(target.rotation, upright, target, uprightTime));
            }

            FPMovement fpMovement = target.GetComponent<FPMovement>();
            if (fpMovement != null)
            {
                // Create new vector with both horizontal and vertical then apply transformations to that, much cleaner
                Vector3 totalVelocity = fpMovement.HorizontalVelocity + fpMovement.VerticalVelocity;
                totalVelocity = relRotation * totalVelocity;
                
                // exiting a ceiling or floor portal (normal is mostly vertical),
                // damp minor sideways walk drift so falling straight out drops vertically like cube
                Vector3 exitNormal = reciever.up.normalized;
                if (Mathf.Abs(exitNormal.y) > 0.8f)
                {
                    totalVelocity.x *= 0.05f;
                    totalVelocity.z *= 0.05f;
                }
                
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

        private void TeleportTraveller(Transform target, Quaternion relRotation)
        {
            // Rotate the thrown object itself (if desired)
            target.rotation = relRotation * target.rotation;

            Rigidbody rb = target.GetComponent<Rigidbody>();
            if (rb != null)
            {
                //Redirect linear momentum through portal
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

        //Trigger callbacks now a single handler to avoid duplicate collison logic
        void OnTriggerEnter(Collider other) => HandleTriggerState(other, true);

        //trigger callback fired when a collider exits the portals trigger
        private void OnTriggerExit(Collider other) => HandleTriggerState(other, false);

        //Handles the register/unregister of  portal travellers and toggles wall collisions
        private void HandleTriggerState(Collider other, bool isEntering)
        {
            bool isPlayer = other.CompareTag("Player");
            bool isTraveller = other.CompareTag("Traveller");

            if (!isPlayer && !isTraveller) return; //Ignore static meshes or non teleportable triggers

            if (isEntering)
            {
                overlappingColliders.Add(other); //Adds collider to the hashset so Update() can track it crossing dot product
            }
            else
            {
                overlappingColliders.Remove(other); //Removes collider from the hashset
            }

            if (surfaceCollider != null) //Toggle wall collision so object can pass through solid surface behind the portal
            {
                Physics.IgnoreCollision(other, surfaceCollider, isEntering);
            }

            if (isPlayer) // Notify player controller to movement state whilst straddling portal
            {
                FPController fpController = other.GetComponentInParent<FPController>();
                if (fpController != null)
                {
                    if (isEntering) fpController.EnterPortal();
                    else fpController.ExitPortal();
                }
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
            playerTransform.rotation = final; //Ensures player ends at the exact upright target rot when timer completes
        }

    }
}