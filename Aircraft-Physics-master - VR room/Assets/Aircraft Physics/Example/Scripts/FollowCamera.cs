using UnityEngine;

namespace BirdPose
{
    /// <summary>Chase camera behind the bird. Follows the bird's heading but ignores its roll / pitch.</summary>
    public class FollowCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 2.5f, -7f);
        public float lookHeight = 1f;
        public float positionSmoothing = 5f;
        public float rotationSmoothing = 6f;

        void LateUpdate()
        {
            if (target == null) return;

            Quaternion heading = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
            Vector3 desired = target.position + heading * offset;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-positionSmoothing * Time.deltaTime));

            Vector3 look = target.position + Vector3.up * lookHeight - transform.position;
            if (look.sqrMagnitude > 0.0001f)
            {
                Quaternion want = Quaternion.LookRotation(look, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-rotationSmoothing * Time.deltaTime));
            }
        }
    }
}
