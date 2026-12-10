using UnityEngine;

namespace PRTL
{
    public class PortalGun : MonoBehaviour
    {
        [Header("Transforms")]
        public Camera playerCamera;
        public Transform portalA;
        public Transform portalB;

        public Transform testTransform;
        public LayerMask portableLayer;
        public LayerMask obstacleLayer;

        [Header("Portal Dimensions")] 
        public float portalWidth = 2f;
        public float portalHeight = 4f;
        public float surfaceOffset = 0.05f;
        
        [Header("Range")]
        public float maxRange = 100f;
        
        [Header("Sound Effects")]
        public AudioSource blueSound;
        public AudioSource orangeSound;
        public AudioSource invalidSound;

        //Pre allocated buffer for Physics.OverlapBoxNonAlloc to avoid a heap allocation every time player shoots portal
        private readonly Collider[] overlapBuffer = new Collider[16]; 
        public float halfWidth => portalWidth * 0.5f;
        public float halfHeight => portalHeight * 0.5f;
        
        void Update()
        {
            if (Input.GetMouseButtonDown(0))
            {
                ShootPortal(portalA, blueSound); // Shoot Portal A and Play sound effect
            } else if (Input.GetMouseButtonDown(1))
            {
                ShootPortal(portalB, orangeSound); // Shoot Portal B and Play sound effect
            }
        }

        //Full portal placement pipeline: Raycast > Align > Fix Overhangs/Intersects > Validate > Place (Enjoy reading!)
        private void ShootPortal(Transform portal, AudioSource portalSound)
        {
            //Creates a ray starting at the centre of the players camera pointing straight forward
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

            //Cast against obstacleLayer so non-portable walls block the shot
            if (Physics.Raycast(ray, out RaycastHit hit, maxRange, obstacleLayer, QueryTriggerInteraction.Ignore))
            {
                //Check if the surface we hit is actually on portableLayer
                bool isPortable = (portableLayer.value & (1 << hit.collider.gameObject.layer)) != 0;

                //Continue if the hit surface is assigned as Portable
                if (isPortable)
                {
                    AlignToSurface(hit, ray.direction); //Positions and rotates the invisible test transfrom flush against a hit surface

                    FixOverhangs(); //Pushes test transform inward if any of the 4 edges hang of a ledge or corner
                    
                    FixIntersects(); //Pushes test transform away if any of its 4 edges clip into an adjacent wall

                    if (CheckOverlap(hit.collider, portal)) //Verify all 4 corners have wall surface and portal doesnt collide with obstacles or other portals
                    {
                        //Copies the validated test transform pos to the actual portal and places placement sound
                        PlacePortal(portal, hit.collider, portalSound);
                        return;
                    }
                }
            }

            // Play invalid sound if ray missed, hit a non-portable wall, or failed overlap checks
            if (invalidSound != null)
            {
                invalidSound.Play();
            }
        }

        //Aligns test transforms position and rotation to the surface normal (walls, floors, ceilings)
        private void AlignToSurface(RaycastHit hit, Vector3 rayDirection)
        {
            Vector3 surfaceNormal = hit.normal; //Hit surfaces outward normal vector
            
            //Check ig hitting a double sided collider where normal faces away from camera (flip it towards us)
            if (Vector3.Dot(surfaceNormal, rayDirection) > 0f)
            {
                surfaceNormal = -surfaceNormal;
            }

            //Places test transform at the hit point and pushes out slightly by the offset to prevent z fighting on wall
            testTransform.position = hit.point + surfaceNormal * surfaceOffset;

            //Default the up axis for vertical walls is world up 0,1,0
            Vector3 upDirection = Vector3.up;
            
            //Check if surface is nearly horizontal (i.e floor or ceiling where normal is parallel to world up (y) )
            if (Mathf.Abs(Vector3.Dot(surfaceNormal, Vector3.up)) > 0.99f)
            {
                //Projects the players look direction onto the floor/ceiling plane so the portal faces player
                Vector3 projectedForward = Vector3.ProjectOnPlane(playerCamera.transform.forward, surfaceNormal).normalized;
                
                //Uses the projected look direction as 'up' with a world forward fallback if looking straight up or down with camera
                upDirection = projectedForward.sqrMagnitude > 0.001f ? projectedForward : Vector3.forward;
            }
            
            //finally sets the test transform forward Z to face out of the wall (surfaccNormal) and its y to align with upDirection
            testTransform.rotation = Quaternion.LookRotation(surfaceNormal, upDirection);
        }

        //Applies the validated test transform pos to the real portal, updates the wall collider and plays portal sound
        private void PlacePortal(Transform portal, Collider hitSurface, AudioSource portalSound)
        {
            portal.position = testTransform.position; //moves actual portal to already valid test transform pos
            portal.rotation = testTransform.rotation; //Rotates actual portal to valid test trasnform rot

            //Retrieves PortalTeleporter component on the portal
            PortalTeleporter teleporter = portal.GetComponentInChildren<PortalTeleporter>();
            
            //Updates teleporters reference to the new wall collider so it can perform ignore collision logic
            if (teleporter != null)
            {
                teleporter.SetSurfaceCollider(hitSurface);
            }
            
            //Activates portals GameObject if its first time being fired in scene
            if (!portal.gameObject.activeSelf)
            {
                portal.gameObject.SetActive(true);
            }

            //Play portal sound effect
            if (portalSound != null)
            {
                portalSound.Play();
            }
        }

        //Detects if any of the 4 edges hang off the edge of a wall/ledge and pulls test transform inward to fix it
        private void FixOverhangs()
        {
            //Local space offsets for the midpoints of the left, right, bottom and top edges
            Vector3[] testPoints = new Vector3[]
            {
                new Vector3(-halfWidth, 0, 0), // Left
                new Vector3( halfWidth, 0, 0), // Right
                new Vector3(0, -halfHeight, 0), // Bottom
                new Vector3(0,  halfHeight, 0)  // Top
            };
            
            //World space directions pointing from each edge back towards the centre of the portal
            Vector3[] inwardDirs = new Vector3[]
            {
                testTransform.right,
                -testTransform.right,
                testTransform.up,
                -testTransform.up
            };

            //For loop to iterate through all four edges (0=left ,1=Right, 2=Bottom, 3=Top)
            for (int i = 0; i < 4; i++)
            {
                //Converts local edge midpoints into world coords
                Vector3 worldEdge = testTransform.TransformPoint(testPoints[i]);
        
                //First check if this edge already has a wall behind it.
                //If a neighbouring ProBuilder tile is supporting this edge, dont run the inward raycast
                Vector3 frontCheck = worldEdge + testTransform.forward * 0.05f;
                Vector3 backCheck = worldEdge - testTransform.forward * (surfaceOffset + 0.01f);
                if (Physics.Linecast(frontCheck, backCheck, portableLayer))
                {
                    continue; //This edge is already on a valid wall piece so skip inward seam check
                }

                //Only if the edge is hanging in mid-air, raycast inward to find the wall edge
                Vector3 edgeOrigin = worldEdge - testTransform.forward * (surfaceOffset + 0.05f);
                //Use halfWidth for left/right edges 'i < 2' and halfHeight for Bottom/top 'i >= 2'                 
                float maxDist = (i < 2) ? halfWidth : halfHeight;

                //Fires ray slightly behind wall plane back towards portal centre to find where the wall ends
                if (Physics.Raycast(edgeOrigin, inwardDirs[i], out RaycastHit hit, maxDist, portableLayer))
                {
                    //Shifts the test transform inward by the exact overhang distance so edge aligns flush with surface edge
                    testTransform.position += inwardDirs[i] * hit.distance;
                }
            }
        }

        //Detects if any of the four edges clip into adjacent wall and pushes test transform away
        private void FixIntersects()
        {
            //World space directions pointing outward from the portal centre toward each of the 4 edges
            Vector3[] outwardDirs = new Vector3[]
            {
                -testTransform.right, //Left
                testTransform.right, //Right
                -testTransform.up, //Bottom
                testTransform.up, //Top
            };
            
            //iterate through all 4 directions
            for (int i = 0; i < 4; i++)
            {
                //Use halfWidth for horizontal checks 'i < 2' and halfHeight for vertical checks 'i >= 2'
                float maxDist = (i < 2) ? halfWidth : halfHeight;
                // Cast outward from the centre slightly in front of the wall to detect perpendicular walls
                if (Physics.Raycast(testTransform.position, outwardDirs[i], out RaycastHit hit, maxDist, obstacleLayer))
                {
                    // Push away from the intersecting wall by the penetration distance 
                    testTransform.position -= outwardDirs[i] * (maxDist - hit.distance);
                }
            }
        }
        
        //Final check. Verify all 4 corners rest on a portable surface and the portal itself isnt overlapping any obstacles
        private bool CheckOverlap(Collider wallCollider, Transform currentPortal)
        {
            //Local space coords for the 4 corners of the portal
            Vector3[] corners = new Vector3[]
            {
                new Vector3(-halfWidth, -halfHeight, 0), //bottom left
                new Vector3( halfWidth, -halfHeight, 0), //bottom right
                new Vector3(-halfWidth,  halfHeight, 0), //top left
                new Vector3( halfWidth,  halfHeight, 0) //top right
            };

            //Check all 4 corners to guarantee no overhangs remain
            foreach (Vector3 corner in corners)
            {
                Vector3 worldCorner = testTransform.TransformPoint(corner); //Converts the local coords into world space
                Vector3 start = worldCorner + testTransform.forward * 0.25f; //Starts the linecast slightly infront of the portals surface
                Vector3 end = worldCorner - testTransform.forward * (surfaceOffset + 0.1f); //Ends the linecast slightly behind wall surface

                //If any corner doesnt hit a portable surface behind it, the portal is hanging over an edge -> fail placement
                if (!Physics.Linecast(start, end, portableLayer))
                {
                    return false;
                }
            }

            //Defines the half size of a thin bounding box matching portals actual dimensions and inset slightly
            Vector3 halfExtents = new Vector3(halfWidth - 0.05f, halfHeight - 0.05f, 0.02f);
            
            //Checks for any solid colliders intersecting the portals volume without allocating a new Collider array
            int overlapCount = Physics.OverlapBoxNonAlloc(
                testTransform.position,
                halfExtents,
                overlapBuffer,
                testTransform.rotation,
                obstacleLayer,
                QueryTriggerInteraction.Ignore
            );

            //Loop through every collider caught inside the overlap box
            for (int i = 0; i < overlapCount; i++)
            {
                Collider col = overlapBuffer[i];
                
                //Ignores the wall the portal is placed on and any colliders belonging to the portal being moved
                if (col == wallCollider || col.transform.IsChildOf(currentPortal) || col.transform == currentPortal)
                {
                    continue;
                }
                //Anything else (Another portal, traveller, wall) blocks placement
                return false;
            }
            
            //All corner linecast and volume overlap checks complete
            return true;
        }
    }
}

