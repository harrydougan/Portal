using UnityEngine;

namespace PRTL
{
   public class ObjectGrabbable : MonoBehaviour
    {
        [SerializeField] private float grabSpeed = 15f;
        [SerializeField] private float rotateSpeed = 12f;
        [SerializeField] private float grabDistance = 3f;
        
        private Rigidbody objectRigidbody;
        private Transform objectGrabPointTransform;
        private PortalTeleporter activePortal; //Tracks which entry portal the cube has passed through.
        
        public bool isGrabbing => objectGrabPointTransform != null;
        private void Awake()
        {
            objectRigidbody = GetComponent<Rigidbody>();
        }
        
        public void Grab(Transform objectGrabPointTransform)
        {
            this.objectGrabPointTransform = objectGrabPointTransform; // Update the grab points transform
            this.activePortal = null; //Clears active Portal field
            objectRigidbody.useGravity = false; // Turn Gravity off when grabbed
            objectRigidbody.angularVelocity = Vector3.zero; //Set angular velocity to zero when object is grabbed
        }

        public void Drop()
        {
            this.objectGrabPointTransform = null; //Clears the field
            this.activePortal = null; //Clears active Portal field
            objectRigidbody.useGravity = true; //Re-enables gravity so object falls.
        }

        public void NotifyTeleported(PortalTeleporter entryPortal)
        {
            if (!isGrabbing)
                return; // Ignores logic below if cube passes through portal on its own. Dropped or pushed etc
            
            if (activePortal != null && entryPortal.reciever == activePortal.transform) //Handles logic if you dangle cube through portal but dont go through yourself and pull it back out
            {
               activePortal = null;
            }
            else
            {
                activePortal = entryPortal; //Stores the portal the cube has crossed so GetGrabPoint knows to project GrabPoint on exit portal
            }
            
            objectRigidbody.linearVelocity = Vector3.zero; //Clears any velocity on exit side
            objectRigidbody.angularVelocity = Vector3.zero;
        }

        public void OnPlayerTeleported()
        {
            activePortal = null; //Resets activePortal so we can do standard tracking
        }

        private void FixedUpdate()
        {
            if (objectGrabPointTransform == null)
                return; //If object isn't held kills FixedUpdate.

            GetGrabPoint(out Vector3 targetPos, out Quaternion targetRot);
            
            Vector3 toTarget = targetPos - objectRigidbody.position;//Calculates vector pointing from objects current pos toward the Grab point

            if (toTarget.magnitude > grabDistance) //Auto Drop cube if it goes behind geometry and player moves away
            {
                Drop();
                return;
            }
            
            //Velocity based movement to prevent clipping through ground/walls
            objectRigidbody.linearVelocity = toTarget * grabSpeed;
            
            //Slerp to smoothly keep object aligned with players view
            Quaternion targetRotation = Quaternion.Slerp(objectRigidbody.rotation, targetRot, Time.fixedDeltaTime * rotateSpeed);
            
            objectRigidbody.MoveRotation(targetRotation);
            objectRigidbody.angularVelocity = Vector3.zero;
        }

        private void GetGrabPoint(out Vector3 targetPos, out Quaternion targetRot)
        {
            //Sets the default target pos to the grab point in front of camera whenever activePortal is null
            targetPos = objectGrabPointTransform.position; 
            targetRot = objectGrabPointTransform.rotation;

            if (activePortal != null && activePortal.reciever != null) //Checks whether the cube is currently across a linked portal from the player
            {
                Vector3 entryToGrab = targetPos - activePortal.transform.position; //Calculation offset from entry portals centre to platers grab point
                
                Quaternion halfTurn = Quaternion.Euler(0, 0, 180); //Half tern used in portals calculations
                Quaternion relativeRotation = activePortal.reciever.rotation * halfTurn * Quaternion.Inverse(activePortal.transform.rotation); //Same Calculation as in Teleport logic to find orientation between entry and exit portal 
                
                targetPos = activePortal.reciever.position + (relativeRotation * entryToGrab); //Projects grab point Pos out exit portal so cube stays in air and avoid the auto drop
                targetRot = relativeRotation * targetRot; //Rotates cubes orientation to match the exit portals perspective
            } 
        }
    }  
}


