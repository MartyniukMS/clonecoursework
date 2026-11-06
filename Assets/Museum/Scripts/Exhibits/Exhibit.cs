using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VirtualMuseum
{
    /// <summary>
    /// Інтерактивний музейний експонат. Отримує події XR Interaction Toolkit
    /// (наведення/вибір), керує підсвіткою та повідомляє систему про вибір експоната.
    /// </summary>
    [DisallowMultipleComponent]
    public class Exhibit : MonoBehaviour
    {
        public ExhibitData data;

        [Header("Ключові точки")]
        [Tooltip("Центр уваги: сюди дивиться/вказує гід")]
        public Transform focusPoint;
        [Tooltip("Де зависає гід, розповідаючи про експонат")]
        public Transform guidePoint;
        [Tooltip("Де з'являється інформаційна панель")]
        public Transform infoPanelAnchor;
        [Tooltip("Точка огляду для користувача (телепортація)")]
        public Transform viewPoint;

        [Header("Взаємодія")]
        public XRBaseInteractable interactable;
        public ExhibitHighlight highlight;

        public UnityEvent onSelected = new UnityEvent();
        public UnityEvent onDeselected = new UnityEvent();

        public static event Action<Exhibit> AnySelected;
        public static event Action<Exhibit> AnyDeselected;
        public static event Action<Exhibit> AnyHoverEntered;

        public static Exhibit Current { get; private set; }

        public bool IsSelected { get; private set; }
        public bool IsHovered => _hoverCount > 0;
        public Vector3 FocusPosition => focusPoint ? focusPoint.position : transform.position;

        int _hoverCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            AnySelected = null;
            AnyDeselected = null;
            AnyHoverEntered = null;
            Current = null;
        }

        void OnEnable()
        {
            if (!interactable) return;
            interactable.hoverEntered.AddListener(OnHoverEntered);
            interactable.hoverExited.AddListener(OnHoverExited);
            interactable.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            if (!interactable) return;
            interactable.hoverEntered.RemoveListener(OnHoverEntered);
            interactable.hoverExited.RemoveListener(OnHoverExited);
            interactable.selectEntered.RemoveListener(OnSelectEntered);
            _hoverCount = 0;
            if (highlight) highlight.SetHovered(false);
        }

        void OnHoverEntered(HoverEnterEventArgs args)
        {
            _hoverCount++;
            if (_hoverCount != 1) return;
            if (highlight) highlight.SetHovered(true);
            FeedbackAudio.Hover(FocusPosition);
            AnyHoverEntered?.Invoke(this);
        }

        void OnHoverExited(HoverExitEventArgs args)
        {
            _hoverCount = Mathf.Max(0, _hoverCount - 1);
            if (_hoverCount == 0 && highlight) highlight.SetHovered(false);
        }

        void OnSelectEntered(SelectEnterEventArgs args) => Select();

        /// <summary>Вибрати експонат (з XR, UI або голосової команди).</summary>
        public void Select()
        {
            if (Current && Current != this) Current.Deselect();
            Current = this;
            IsSelected = true;
            if (highlight)
            {
                highlight.SetSelected(true);
                highlight.Flash();
            }
            FeedbackAudio.Select(FocusPosition);
            onSelected.Invoke();
            AnySelected?.Invoke(this);
        }

        public void Deselect()
        {
            if (!IsSelected) return;
            IsSelected = false;
            if (highlight) highlight.SetSelected(false);
            if (Current == this) Current = null;
            onDeselected.Invoke();
            AnyDeselected?.Invoke(this);
        }

        void OnDrawGizmosSelected()
        {
            DrawPoint(focusPoint, Color.yellow);
            DrawPoint(guidePoint, Color.cyan);
            DrawPoint(infoPanelAnchor, Color.magenta);
            DrawPoint(viewPoint, Color.green);
        }

        static void DrawPoint(Transform t, Color c)
        {
            if (!t) return;
            Gizmos.color = c;
            Gizmos.DrawWireSphere(t.position, 0.08f);
            Gizmos.DrawLine(t.position, t.position + t.forward * 0.3f);
        }
    }
}
