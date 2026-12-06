using UnityEngine;

public class ObjectGrabbable : MonoBehaviour
    {
        private Rigidbody objectRigidbody;
        private Transform objectGrabPointTransform;

        private void Awake()
        {
            objectRigidbody = GetComponent<Rigidbody>();
        }
        public void Grab(Transform objectGrabPointTransform)
        {
            this.objectGrabPointTransform = objectGrabPointTransform; // Update the grab points transform
            objectRigidbody.useGravity = false; // Turn Gravity off when grabbed
        }

        public void Drop()
        {
            this.objectGrabPointTransform = null; //Clears the field
            objectRigidbody.useGravity = true; //Re-enables gravity so object falls.
        }

        private void FixedUpdate()
        {
            if (objectGrabPointTransform != null)
            {
                float lerpSpeed = 10f;
                Vector3 newPosition = Vector3.Lerp(transform.position, objectGrabPointTransform.position, Time.deltaTime * lerpSpeed);
                objectRigidbody.MovePosition(newPosition);
            }
        }
    } 

