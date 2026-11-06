using System;
using TMPro;
using UnityEngine;

namespace VirtualMuseum
{
    /// <summary>
    /// «Хмаринка» з репліками гіда (World Space UI) з ефектом друкарської машинки.
    /// </summary>
    public class GuideSpeechBubble : MonoBehaviour
    {
        public Canvas canvas;
        public CanvasGroup canvasGroup;
        public RectTransform panel;
        public TMP_Text text;
        public float width = 620f;
        public Vector2 padding = new Vector2(36f, 28f);
        public float charsPerSecond = 38f;
        public float fadeSpeed = 6f;

        /// <summary>Викликається, коли з'являється нова порція символів (для «голосу» гіда).</summary>
        public event Action<int> CharactersRevealed;

        float _alpha;
        bool _visible;
        float _revealed;
        int _total;
        float _hideAt = -1f;

        public bool IsRevealing => _visible && _revealed < _total;

        void Awake()
        {
            if (canvasGroup) canvasGroup.alpha = 0f;
            if (canvas) canvas.enabled = false;
        }

        /// <summary>Показати репліку. Повертає орієнтовну тривалість показу.</summary>
        public float Show(string message, float holdAfter = 2.5f)
        {
            if (!text) return 0f;
            text.text = message;
            text.maxVisibleCharacters = 99999;
            // спершу даємо текстові «нескінченну» висоту, щоб TMP розклав рядки за реальною шириною
            if (panel) panel.sizeDelta = new Vector2(width, 2000f);
            text.ForceMeshUpdate();
            _total = text.textInfo.characterCount;
            float h = Mathf.Max(text.preferredHeight, text.textBounds.size.y);
            if (panel) panel.sizeDelta = new Vector2(width, h + padding.y * 2f + text.fontSize * 0.35f);
            _revealed = 0f;
            text.maxVisibleCharacters = 0;
            _visible = true;
            if (canvas) canvas.enabled = true;
            float revealTime = _total / Mathf.Max(1f, charsPerSecond);
            _hideAt = holdAfter >= 0f ? Time.time + revealTime + holdAfter : -1f;
            return revealTime + Mathf.Max(0f, holdAfter);
        }

        public void Hide()
        {
            _visible = false;
            _hideAt = -1f;
        }

        public void RevealAll()
        {
            _revealed = _total;
            if (text) text.maxVisibleCharacters = _total;
        }

        void Update()
        {
            if (_visible && _revealed < _total)
            {
                int before = Mathf.FloorToInt(_revealed);
                _revealed = Mathf.Min(_total, _revealed + charsPerSecond * Time.deltaTime);
                int after = Mathf.FloorToInt(_revealed);
                if (text) text.maxVisibleCharacters = after;
                if (after > before) CharactersRevealed?.Invoke(after);
            }

            if (_hideAt > 0f && Time.time >= _hideAt) Hide();

            float target = _visible ? 1f : 0f;
            if (!Mathf.Approximately(_alpha, target))
            {
                _alpha = Mathf.MoveTowards(_alpha, target, Time.deltaTime * fadeSpeed);
                if (canvasGroup) canvasGroup.alpha = _alpha;
                if (panel) panel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, _alpha);
                if (canvas) canvas.enabled = _alpha > 0.001f;
            }
        }
    }
}
