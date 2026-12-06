using UnityEngine;

public class ObjectGrabbable : MonoBehaviour
    {
        [SerializeField] private float grabSpeed = 15f;
        [SerializeField] private float rotateSpeed = 12f;
        [SerializeField] private float grabDistance = 3f;
        
        private Rigidbody objectRigidbody;
        private Transform objectGrabPointTransform;
        
        public bool isGrabbing => objectGrabPointTransform != null;
        private void Awake()
        {
            objectRigidbody = GetComponent<Rigidbody>();
        }
        
        public void Grab(Transform objectGrabPointTransform)
        {
            this.objectGrabPointTransform = objectGrabPointTransform; // Update the grab points transform
            objectRigidbody.useGravity = false; // Turn Gravity off when grabbed
            objectRigidbody.angularVelocity = Vector3.zero; //Set angular velocity to zero when object is grabbed
        }

        public void Drop()
        {
            this.objectGrabPointTransform = null; //Clears the field
            objectRigidbody.useGravity = true; //Re-enables gravity so object falls.
        }

        private void FixedUpdate()
        {
            if (objectGrabPointTransform == null)
                return; //If object isn't held kills FixedUpdate.
            
            Vector3 toTarget = objectGrabPointTransform.position - objectRigidbody.position;//Calculates vector pointing from objects current pos toward the Grab point

            if (toTarget.magnitude > grabDistance) //Auto Drop cube if it goes behind geometry and player moves away
            {
                Drop();
                return;
            }
            
            //Velocity based movement to prevent clipping through ground/walls
            objectRigidbody.linearVelocity = toTarget * grabSpeed;
            
            //Slerp to smoothly keep object aligned with players view
            Quaternion targetRotation = Quaternion.Slerp(objectRigidbody.rotation, objectGrabPointTransform.rotation, Time.fixedDeltaTime * rotateSpeed);
            
            objectRigidbody.MoveRotation(targetRotation);
            objectRigidbody.angularVelocity = Vector3.zero;
        }
    } 

