using UnityEngine;

namespace PRTL
{
    public class PlayerPickupDrop : MonoBehaviour
    {
        [SerializeField] private Transform playerCameraTransform;
        [SerializeField] private Transform objectGrabPointTransform;
        [SerializeField] private LayerMask pickUpLayerMask;
        [SerializeField] private float pickUpDistance = 3f;
        
        private ObjectGrabbable objectGrabbable;
        public ObjectGrabbable GrabbedObject => objectGrabbable; //Exposes ObjectGrabbable as a read only so Teleporter script can notify whne player crosses portal plane.
        
        private void Update()
        {
            //Keep script synced (Is we auto drop bc of distance prevent having to press E twice on the next pickup)
            if (objectGrabbable != null && !objectGrabbable.isGrabbing)
            {
                objectGrabbable = null;
            }
            
            if (Input.GetKeyDown(KeyCode.E))
            {
                if (objectGrabbable == null)
                {
                    //Not carrying an object, try to grab!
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



}
   