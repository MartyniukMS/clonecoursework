using UnityEngine;

namespace VirtualMuseum
{
    /// <summary>
    /// Візуальний зворотний зв'язок експоната: м'яке світіння матеріалів, пульсуюче кільце
    /// на підлозі та підсилення прожектора при наведенні/виборі.
    /// </summary>
    public class ExhibitHighlight : MonoBehaviour
    {
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Рендерери, які підсвічуються (емісія)")]
        public Renderer[] glowRenderers;

        [Tooltip("Кільце-індикатор навколо експоната")]
        public Renderer haloRing;

        [Tooltip("Прожектор експоната")]
        public Light spotLight;

        public Color hoverColor = new Color(1f, 0.82f, 0.45f);
        public Color selectColor = new Color(0.45f, 0.85f, 1f);
        [Range(0f, 2f)] public float hoverEmission = 0.18f;
        [Range(0f, 2f)] public float selectEmission = 0.3f;
        public float spotBoost = 1.35f;
        [Range(0f, 1f)] public float idleHaloLevel = 0.18f;
        [Tooltip("Максимальна непрозорість ореолу (при наведенні)")]
        [Range(0f, 1f)] public float haloAlpha = 0.6f;

        MaterialPropertyBlock _mpb;
        float _baseSpotIntensity;
        float _hoverWeight, _selectWeight, _flash;
        bool _hovered, _selected;
        Color _ringBaseColor;
        bool _hasRingColor;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (spotLight) _baseSpotIntensity = spotLight.intensity;
            if (haloRing && haloRing.sharedMaterial && haloRing.sharedMaterial.HasProperty(BaseColorId))
            {
                _ringBaseColor = haloRing.sharedMaterial.GetColor(BaseColorId);
                _hasRingColor = true;
            }
            Apply(true);
        }

        public void SetHovered(bool value) => _hovered = value;
        public void SetSelected(bool value) => _selected = value;
        public void Flash() => _flash = 1f;

        void Update()
        {
            float dt = Time.deltaTime;
            _hoverWeight = Mathf.MoveTowards(_hoverWeight, _hovered ? 1f : 0f, dt * 5f);
            _selectWeight = Mathf.MoveTowards(_selectWeight, _selected ? 1f : 0f, dt * 3f);
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 2.5f);
            Apply(false);
        }

        void Apply(bool force)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
            float emission = _hoverWeight * hoverEmission + _selectWeight * selectEmission * pulse + _flash * 0.6f;
            Color color = Color.Lerp(hoverColor, selectColor, _selectWeight);

            if (glowRenderers != null)
            {
                foreach (var r in glowRenderers)
                {
                    if (!r) continue;
                    if (emission <= 0.001f)
                    {
                        if (force || r.HasPropertyBlock()) r.SetPropertyBlock(null);
                        continue;
                    }
                    _mpb.Clear();
                    _mpb.SetColor(EmissionColorId, color * emission);
                    r.SetPropertyBlock(_mpb);
                }
            }

            if (haloRing)
            {
                // у спокої ледь помітне, при наведенні/виборі - яскраве
                float ring = idleHaloLevel + (1f - idleHaloLevel) * Mathf.Max(_hoverWeight, _selectWeight * pulse, _flash);
                _mpb.Clear();
                Color baseC = _hasRingColor ? _ringBaseColor : Color.white;
                _mpb.SetColor(BaseColorId, new Color(baseC.r, baseC.g, baseC.b, haloAlpha * ring));
                _mpb.SetColor(EmissionColorId, color * (0.6f + 2.4f * Mathf.Max(_hoverWeight, _selectWeight, _flash)) * ring);
                haloRing.SetPropertyBlock(_mpb);
            }

            if (spotLight)
            {
                float k = 1f + (spotBoost - 1f) * Mathf.Max(_hoverWeight, _selectWeight) + _flash * 0.3f;
                spotLight.intensity = _baseSpotIntensity * k;
            }
        }
    }
}
