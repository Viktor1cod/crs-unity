using UnityEngine;

namespace CRS.Game.World
{
    /// <summary>Visual suspension, steering and rolling; the district Rigidbody owns movement.</summary>
    public sealed class VehicleMotion : MonoBehaviour
    {
        public Transform Body;
        public Transform[] Steering;
        public Transform[] Wheels;
        public float WheelRadius = .325f;
        private Vector3 previousPosition;
        private float steeringInput, steeringAngle, rollAngle, previousSpeed;
        private Transform vehicle;

        private void OnEnable() { vehicle = transform.parent; ResetMotion(); }
        public void SetSteering(float input) { steeringInput = Mathf.Clamp(input, -1, 1); }
        public void ResetMotion()
        {
            if (vehicle == null) vehicle = transform.parent;
            previousPosition = vehicle != null ? vehicle.position : transform.position;
            previousSpeed = 0;
            if (Body != null) Body.localRotation = Quaternion.identity;
        }
        private void LateUpdate()
        {
            if (vehicle == null || Time.deltaTime <= 0) return;
            Vector3 delta = vehicle.position - previousPosition;
            previousPosition = vehicle.position;
            // A reset or save restoration is not wheel travel.
            if (delta.sqrMagnitude > 9) { ResetMotion(); return; }
            float distance = Vector3.Dot(delta, vehicle.forward);
            float velocity = distance / Time.deltaTime;
            rollAngle = Mathf.Repeat(rollAngle + distance / WheelRadius * Mathf.Rad2Deg, 360);
            steeringAngle = Mathf.Lerp(steeringAngle, steeringInput * 28, 1 - Mathf.Exp(-12 * Time.deltaTime));
            foreach (var pivot in Steering) if (pivot != null) pivot.localRotation = Quaternion.Euler(0, steeringAngle, 0);
            foreach (var wheel in Wheels) if (wheel != null) wheel.localRotation = Quaternion.Euler(rollAngle, 0, 0);
            float acceleration = Mathf.Clamp((velocity - previousSpeed) / Time.deltaTime, -15, 15);
            previousSpeed = velocity;
            if (Body != null)
            {
                var target = Quaternion.Euler(-acceleration * .10f, 0, steeringInput * Mathf.Clamp(velocity / 10, -1, 1) * 2.5f);
                Body.localRotation = Quaternion.Slerp(Body.localRotation, target, 1 - Mathf.Exp(-7 * Time.deltaTime));
            }
        }
    }
}
