using UnityEngine;

namespace VirtualMuseum
{
    /// <summary>Мерехтіння полум'я смолоскипа (зміна інтенсивності за шумом Перліна).</summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        public float amount = 0.25f;
        public float speed = 6f;

        Light _light;
        float _base;
        float _seed;

        void Awake()
        {
            _light = GetComponent<Light>();
            _base = _light.intensity;
            _seed = Random.value * 100f;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(_seed, Time.time * speed) - 0.5f;
            _light.intensity = _base * (1f + n * 2f * amount);
        }
    }
}
