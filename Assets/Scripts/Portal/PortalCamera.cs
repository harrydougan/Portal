
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;


namespace PRTL
{
    public class PortalCamera : MonoBehaviour
    {
        public Transform playerCamera;
        public Transform portal;        // The Plane this camera is rendering behind
        public Transform otherPortal;   // The entrance Plane the player is looking into

        public Camera portalCamera;
        public Camera mainCamera;

        [Header("Recursion Settings")]
        [Range(1, 10)]
        public int recursionLimit = 5;
        public MeshRenderer portalScreenRenderer; //Plane mesh renderer on other protal.

        [Header("Oblique Clipping Settings")]
        public float nearClipOffset = 0.05f;
        public float nearClipLimit = 0.1f;

        private Vector3[] renderPositions;
        private Quaternion[] renderRotations;
        private Plane[] frustumPlanes = new Plane[6];

        //Define 4x4 rotation matrix here
        private static readonly Matrix4x4 HalfTurnMatrix = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 180f));
        
        private void Awake()
        {
            //Initialise the pos and rot arrays to match recursionLimit before rendering begins
            UpdateArraySize();
        }


        private void LateUpdate()
        {
            //Stops LateUpdate running if references missing or portal isnt visible on screen
            if (!CanRenderPortal())
                return;
            
            //Reallocates the arrays only if changed in inspector
            UpdateArraySize();

            //Calculates virtual cams pos/rot moving forward from player into deepest recursion
            CalculateRecursivePositions();

            //Renders each cameras view backwards from deepest recursion out to the surface render texture
            RenderRecursiveViews();
            
        }

        private bool CanRenderPortal() //Ensures all checks complete before initiating expensive Matrix work
        {
            //Ensures none of the required references are missing in scene
            if (playerCamera == null || portal == null || otherPortal == null || portalCamera == null || mainCamera == null)
                return false;
            
            //Ensures Portal Camera has a RenderTexture assigned to draw into it
            if (portalCamera.targetTexture == null)
                return false;

            //Note: Ive decided to leave this disabled as Ive noticed in the build version of game. It causes microstuttering when turning quickly towards a portal.
            //Keeping it off as a performance measure for now
            
            //Skip the entire recursion loop if the entrance portal isn't inside the player's view frustum
            /*
            if (portalScreenRenderer != null  && !VisibleFromCamera(portalScreenRenderer, mainCamera))
                return false;
            */
            
            //If all checks pass, safe to proceed with portal rendering
            return true;
        }

        private void UpdateArraySize() //Ensures storage arrays match the current recursion limit without doing it every frame
        {
            //Checks if arrays havent been created yet or if recursionLimit is modified in inspector
            if (renderPositions == null || renderPositions.Length != recursionLimit)
            {
                renderPositions = new Vector3[recursionLimit]; //Creates a new Vec3 array sized to the recursionLimit set
                renderRotations = new Quaternion[recursionLimit]; //Creates a new Quat array sized to recursionLimit set
            }
        }

        private void CalculateRecursivePositions()
        {
            //Start from the players camera world matrix
            Matrix4x4 localToWorldMatrix = playerCamera.localToWorldMatrix;

            //Step forward (0 -> recursionLimit - 1) to compound the transform +1 recursion layer deeper each loop
            for (int i = 0; i < recursionLimit; i++)
            {
                //Transform from entrance portal's local space -> flip 180 around local Z -> exit portal world space
                localToWorldMatrix = portal.localToWorldMatrix * HalfTurnMatrix * otherPortal.worldToLocalMatrix * localToWorldMatrix;

                renderPositions[i] = localToWorldMatrix.GetColumn(3); //Stores the position vector x, y, z from column 3 in matrix
                renderRotations[i] = localToWorldMatrix.rotation; //Stores the orientation quat from matrix
            }
        }

        private void RenderRecursiveViews()
        {
            //Creates a URP SingleCameraRequest struct targeting the portals cameras renderTexture
            var request = new UniversalRenderPipeline.SingleCameraRequest
            {
                destination = portalCamera.targetTexture
            };
            
            //Questions the active render pipeline once to verify manuel render requests are supported
            bool supportRequest = RenderPipeline.SupportsRenderRequest(portalCamera, request);
            
            //Render backwards (recursionLimit - 1 -> 0) so deeper passes populate the RenderTexture for shallower passes
            for (int i = recursionLimit - 1; i >= 0; i--)
            {
                //Moves and rotates the physical portal camera to the calculated virtual vierwpoint for 'i'
                portalCamera.transform.SetPositionAndRotation(renderPositions[i], renderRotations[i]);

                //Checks if portal screen mesh renderer is assigned
                if (portalScreenRenderer != null)
                {
                    //Hides the screen mesh on the deepest pass (so we can see the world behind it instead of a black screen)
                    //This enables it for all shallower passes so they display the newly rendered texture
                    portalScreenRenderer.enabled = (i != recursionLimit - 1);
                }
                
                //Tilts portal cameras near clipping plane to align flush with exit portal hiding walls behind the exit
                SetNearClipPlane();
                
                //Checks URP supports the manuel render requests
                if (supportRequest)
                {
                    //Renders portal cameras current view into its renderTexture immediately 
                    RenderPipeline.SubmitRenderRequest(portalCamera, request);
                }
            }
            
            //Ensures portals render screen is re-enabled after the loop so main camera can see it again
            if (portalScreenRenderer != null)
            {
                portalScreenRenderer.enabled = true;
            }
        }
        
        //Note: As stated above Ive disabled this due to performance issues.
        /*
        //Tests whether a Renderers bounding box is visible inside a Main cameras view frustum
        private bool VisibleFromCamera(Renderer renderer, Camera cam)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
            return GeometryUtility.TestPlanesAABB(frustumPlanes, renderer.bounds);
        }
        */
        
        //Modifies portal cams projection matrix so its near clip plane slices cleanly along exit portals surface
        void SetNearClipPlane()
        {
            Transform clipPlane = portal;//Storing a ref to our exit portals transform.
            //System.Math.Sign reduces result to 1 or -1 so we can flip later.
            int dot = System.Math.Sign(Vector3.Dot(clipPlane.up, clipPlane.position - portalCamera.transform.position)); //Creates a vector pointing from cam straight to portal.
                                                                                                                        //Compares the Vector agaisnt portals normal.
                                                                                                                        //If they point the same direction (camera behind portal) dot product = 1.
                                                                                                                        //If they point in opposite directions (Camera infront portal) dot product = -1

            Vector3 camSpacePos = portalCamera.worldToCameraMatrix.MultiplyPoint(clipPlane.position);//Transforms the portals world pos into portal cameras local coords (MultiplyPoints
                                                                                                     //allows us to get trans, rot and scale)
            Vector3 camSpaceNormal = portalCamera.worldToCameraMatrix.MultiplyVector(clipPlane.up) * dot; //Transforms portals normal direction clipPlane.up into
                                                                                                          //camera space. Multiplying by Dot (+1 to -1) makes sure that the normal points
                                                                                                          //away from the camera. Ensuring Unity clips whatever is behind the plane. 

            float camSpaceDst = -Vector3.Dot(camSpacePos, camSpaceNormal) + nearClipOffset; //Calculates the signed perpendicular dis from cameras origin to the portal plane and offsets slightly

            // Don't use oblique clip plane if very close to portal
            if (Mathf.Abs(camSpaceDst) > nearClipLimit)
            {
                Vector4 clipPlaneCameraSpace = new Vector4(camSpaceNormal.x, camSpaceNormal.y, camSpaceNormal.z, camSpaceDst);//Packs the plane equation calculated in camSpaceDst into Vec4 format 

                //Update projection based on new clip plane
                //Calculate matrix with player cam so that player camera settings (fov, etc) are used
                portalCamera.projectionMatrix = mainCamera.CalculateObliqueMatrix(clipPlaneCameraSpace);
            }
            else
            {
                portalCamera.projectionMatrix = mainCamera.projectionMatrix;//If camera is closer than nearClipLimit. Fallback to standard projection matrix until player finishes crossing.
            }
        }
    }
}