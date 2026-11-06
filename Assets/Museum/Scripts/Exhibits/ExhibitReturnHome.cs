using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VirtualMuseum
{
    /// <summary>
    /// Повертає експонат, який можна взяти в руки, назад на постамент після того, як користувач його відпустив.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class ExhibitReturnHome : MonoBehaviour
    {
        [Tooltip("Затримка перед поверненням, с")]
        public float delay = 1.5f;
        [Tooltip("Тривалість повернення, с")]
        public float duration = 0.9f;
        [Tooltip("Висота дуги під час повернення, м")]
        public float arcHeight = 0.08f;

        XRGrabInteractable _grab;
        Rigidbody _rb;
        Transform _homeParent;
        Vector3 _homeLocalPos;
        Quaternion _homeLocalRot;
        Coroutine _routine;

        public bool IsHome { get; private set; } = true;

        void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            _rb = GetComponent<Rigidbody>();
            _homeParent = transform.parent;
            _homeLocalPos = transform.localPosition;
            _homeLocalRot = transform.localRotation;
        }

        void OnEnable()
        {
            _grab.selectEntered.AddListener(OnGrabbed);
            _grab.selectExited.AddListener(OnReleased);
        }

        void OnDisable()
        {
            _grab.selectEntered.RemoveListener(OnGrabbed);
            _grab.selectExited.RemoveListener(OnReleased);
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            IsHome = false;
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (_grab.isSelected) return;
            _routine = StartCoroutine(ReturnRoutine());
        }

        Vector3 HomePosition => _homeParent ? _homeParent.TransformPoint(_homeLocalPos) : _homeLocalPos;
        Quaternion HomeRotation => _homeParent ? _homeParent.rotation * _homeLocalRot : _homeLocalRot;

        IEnumerator ReturnRoutine()
        {
            yield return new WaitForSeconds(delay);
            if (_grab.isSelected) yield break;

            if (_rb && !_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;
            FeedbackAudio.ReturnHome(startPos);

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(0.01f, duration);
                float e = Mathf.SmoothStep(0f, 1f, t);
                Vector3 p = Vector3.Lerp(startPos, HomePosition, e) + Vector3.up * (Mathf.Sin(e * Mathf.PI) * arcHeight);
                transform.SetPositionAndRotation(p, Quaternion.Slerp(startRot, HomeRotation, e));
                yield return null;
            }

            if (_homeParent && transform.parent != _homeParent) transform.SetParent(_homeParent, true);
            transform.localPosition = _homeLocalPos;
            transform.localRotation = _homeLocalRot;
            IsHome = true;
            _routine = null;
        }
    }
}
