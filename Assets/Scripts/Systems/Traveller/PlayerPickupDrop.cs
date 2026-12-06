using UnityEngine;

    public class PlayerPickupDrop : MonoBehaviour
    {
        [SerializeField] private Transform playerCameraTransform;
        [SerializeField] private Transform objectGrabPointTransform;
        [SerializeField] private LayerMask pickUpLayerMask;
        
        private ObjectGrabbable objectGrabbable;
        
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                if (objectGrabbable == null)
                {
                    //Not carrying an object, try to grab!
                    float pickUpDistance = 3f; //Distance player can pick up object.
                    if (Physics.Raycast(playerCameraTransform.position, playerCameraTransform.forward,
                            out RaycastHit raycastHit, pickUpDistance, pickUpLayerMask))
                    {
                        if (raycastHit.transform.TryGetComponent(out objectGrabbable)) // Does object have the correct script
                        {
                            objectGrabbable.Grab(objectGrabPointTransform); //Calling Grab function from other script passing in the GrabPoint Transform
                        }
                    }  
                }
                else
                {
                    //Currently carrying object, drop!
                    objectGrabbable.Drop();
                    objectGrabbable = null;
                }
            }
        }
    }  


