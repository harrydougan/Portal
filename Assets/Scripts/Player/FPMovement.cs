
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem.XR;

namespace PRTL
{
    public class FPMovement : FPModule
    {
        [Header("Movement Parameters")]
        [SerializeField] float maxSpeed = 6.5f; //Max ground speed
        [SerializeField] float crouchSpeedMultiplier = 0.34f; //Scales maxSpeed while crouching
        [SerializeField] float groundAccelerate = 10f; //How quick player reaches maxSpeed on ground
        [SerializeField] float airAccelerate = 10f; //How responsive mid-air strafing is
        [SerializeField] float maxAirWishSpeed = 1.0f; //Caps target air speed s portal momentum is preserved
        [SerializeField] float friction = 4f; //Ground friction multiplier applied before accel
        [SerializeField] float decelSpeed = 2.5f; //Min speed threshold used for friction stopping

        [Header("Physics Parameters")]
        [SerializeField] float gravityScale = 2f;

        [Header("Push Settings")]
        [SerializeField] float pushPower = 2.0f;
        [SerializeField] float weightLimit = 50.0f;
        Vector3 horizontalVelocity = new();
        Vector3 verticalVelocity = new();

        public Vector3 HorizontalVelocity
        {
            get => horizontalVelocity;
            set => horizontalVelocity = value;
        }

        public Vector3 VerticalVelocity
        {
            get => verticalVelocity;
            set => verticalVelocity = value;
        }



        bool HasMoveInput => Controller.MoveInput != Vector2.zero;

        #region Unity Methods
        private void Start()
        {
            Controller.SetVerticalSpeed += SetVerticalSpeed;
            Controller.SetHorizontalVelocity += SetHorizontalVelocity;
        }
        private void Update()
        {
            //Convert 2D movement input into a normalised world space direction rel to direction player is facing
            Vector3 wishDir = (Controller.MoveInput.x * Root.right + Controller.MoveInput.y * Root.forward).normalized;
            float currentMaxSpeed = Controller.IsCrouching ? maxSpeed * crouchSpeedMultiplier : maxSpeed;

            //In source valve seperate ground physics from air physics so ive tried to do the same here.
            if (Controller.Grounded && !Controller.IsInPortal)
            {
                ApplyFriction();
                Accelerate(wishDir, currentMaxSpeed, groundAccelerate);
            }
            else
            {
                AirAccelerate(wishDir, currentMaxSpeed, airAccelerate);
            }

            Vector3 motion = horizontalVelocity * Time.deltaTime;

            ApplyGravity(ref motion);

            if (CharacterController.enabled)
            {
                CharacterController.Move(motion);
            }

            Controller.VerticalSpeed = verticalVelocity.y;

        }
        #endregion

        //Applies ground friction above decelSpeed, and linear friction below it
        void ApplyFriction()
        {
            float speed = horizontalVelocity.magnitude;
            
            //Prevents micro slidding by snapping to zero
            if (speed < 0.001f)
            {
                horizontalVelocity = Vector3.zero;
                return;
            }
            
            //Use deceleration speed as the floor for friction calculation so low speed still feels snappy
            float control = speed < decelSpeed ? decelSpeed : speed;
            float drop = control * friction * Time.deltaTime;

            //Scale our existing velocity down without changing movement direction
            float newSpeed = Mathf.Max(speed - drop, 0f);
            horizontalVelocity *= (newSpeed / speed);
        }

        //Source style acceleration only caps speed along the wishDirection rather than the total horizontal velocity
        void Accelerate(Vector3 wishDir, float wishSpeed, float accel)
        {
            //Projects current velocity onto the desired direction
            float currentSpeed = Vector3.Dot(horizontalVelocity, wishDir);
            float addSpeed = wishSpeed - currentSpeed;
            
            //Return nothing if we are already moving at or faster than wishSpeed
            if(addSpeed <= 0f)
                return;
            
            //Calculate velocity gain for this frame and clamp to avoid overshooting wishSpeed
            float accelSpeed = accel * wishSpeed * Time.deltaTime;
            if (accelSpeed > addSpeed)
            {
                accelSpeed = addSpeed;
            }
            
            horizontalVelocity += wishDir * accelSpeed;
        }

        //This handles mid-air strafing by capping the target wishSpeed while keeping full acceleration snap
        void AirAccelerate(Vector3 wishDir, float wishSpeed, float accel)
        {
            //Cap targer speed to maxAirWishspeed so holding W in mid-air wont break the portals launch
            float cappedWishSpeed = Mathf.Min(wishSpeed, maxAirWishSpeed);
            
            //P{roject current velocity onto wishDir; allows air strafing
            float currentSpeed = Vector3.Dot(horizontalVelocity, wishDir);
            float addSpeed = cappedWishSpeed - currentSpeed;

            if (addSpeed <= 0f)
                return;
            
            //Multiply by uncapped wishspeed so inital air strafe stays responsive 
            float accelSpeed = accel * wishSpeed * Time.deltaTime;
            if (accelSpeed > addSpeed)
            {
                accelSpeed = addSpeed;
            }
            
            horizontalVelocity += wishDir * accelSpeed;
        }
        void ApplyGravity(ref Vector3 motion) 
        {
            // If player hits head on a ceiling while moving upward, stop upward momentum.
            if (Controller.DistanceToCeiling <= 0.1f && verticalVelocity.y > 0f)
            {
                verticalVelocity.y = 0f;
            }

            if (!Controller.Grounded || Controller.IsInPortal) // Do not reset vertical velocity if the player is currently inside a portal trigger
            {
                verticalVelocity += Physics.gravity * gravityScale * Time.deltaTime;
            }
            else if (verticalVelocity.y <=0f) // Lets us jump whilst grounded
            {
                verticalVelocity = Vector3.down * 4f; // Stick to ground
            }

            motion += verticalVelocity * Time.deltaTime;
            
        }

        void SetVerticalSpeed(float verticalSpeed)
        {
            verticalVelocity.y = verticalSpeed;
        }

        void SetHorizontalVelocity(Vector3 horizontalVelocity)
        {
            this.horizontalVelocity = horizontalVelocity;
        }

        //For colliding with pushable objects
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody targetRb = hit.collider.attachedRigidbody;

            //Skip if no Rigidbody, or if it is kinematic
            if (targetRb == null || targetRb.isKinematic)
                return;

            //Don't push objects we are standing on (normal pointing mostly upward)
            if (hit.moveDirection.y < -0.3f)
                return;

            //Skip objects heavier than the player's push limit
            if (targetRb.mass > weightLimit)
                return;

            //Calculate push direction purely along horizontal axes
            Vector3 pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

            //Apply impulse at contact point or to center of mass
            targetRb.AddForce(pushDir * pushPower, ForceMode.Impulse);
        }
    }
}