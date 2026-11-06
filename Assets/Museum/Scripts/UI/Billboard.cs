using UnityEngine;

namespace VirtualMuseum
{
    /// <summary>Повертає об'єкт обличчям до камери користувача (лише по горизонталі за замовчуванням).</summary>
    public class Billboard : MonoBehaviour
    {
        public bool yawOnly = true;
        public float smoothing = 8f;

        Camera _cam;

        void LateUpdate()
        {
            if (!_cam) _cam = Camera.main;
            if (!_cam) return;
            Vector3 dir = transform.position - _cam.transform.position;
            if (yawOnly) dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            Quaternion target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = smoothing > 0f
                ? Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime))
                : target;
        }
    }
}
