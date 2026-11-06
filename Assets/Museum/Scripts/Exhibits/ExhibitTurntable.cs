using UnityEngine;

namespace VirtualMuseum
{
    /// <summary>
    /// Поворотний столик: під час огляду вибраного експоната повільно обертає його,
    /// щоб користувач побачив модель з усіх боків; після закриття плавно повертає у вихідне положення.
    /// </summary>
    public class ExhibitTurntable : MonoBehaviour
    {
        public Exhibit exhibit;
        public Transform target;
        [Tooltip("Швидкість обертання, градусів/с")]
        public float speed = 18f;

        Quaternion _rest;
        float _angle;
        float _weight;

        void Awake()
        {
            if (!target) target = transform;
            _rest = target.localRotation;
        }

        void Update()
        {
            bool active = exhibit && exhibit.IsSelected;
            _weight = Mathf.MoveTowards(_weight, active ? 1f : 0f, Time.deltaTime * 1.5f);
            if (active)
            {
                _angle = Mathf.Repeat(_angle + speed * _weight * Time.deltaTime, 360f);
            }
            else if (_angle > 0.01f)
            {
                // повертаємось до 0 найкоротшим шляхом
                float delta = Mathf.DeltaAngle(_angle, 0f);
                _angle = Mathf.Repeat(_angle + Mathf.Clamp(delta, -60f * Time.deltaTime, 60f * Time.deltaTime), 360f);
                if (Mathf.Abs(Mathf.DeltaAngle(_angle, 0f)) < 0.05f) _angle = 0f;
            }
            target.localRotation = _rest * Quaternion.Euler(0f, _angle, 0f);
        }
    }
}
