using System.Collections.Generic;
using UnityEngine;

namespace VirtualMuseum
{
    /// <summary>
    /// Централізоване відтворення звукового зворотного зв'язку (наведення, вибір, відкриття панелей тощо).
    /// Використовує пул просторових AudioSource, щоб звук лунав з місця взаємодії.
    /// </summary>
    public class FeedbackAudio : MonoBehaviour
    {
        public static FeedbackAudio Instance { get; private set; }

        [Header("Стандартні звуки")]
        public AudioClip hover;
        public AudioClip select;
        public AudioClip panelOpen;
        public AudioClip panelClose;
        public AudioClip button;
        public AudioClip returnHome;

        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [SerializeField] int poolSize = 8;

        readonly List<AudioSource> _pool = new List<AudioSource>();
        int _next;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject("FeedbackVoice_" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 1.5f;
                src.maxDistance = 18f;
                src.dopplerLevel = 0f;
                _pool.Add(src);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            if (Instance == null)
            {
                AudioSource.PlayClipAtPoint(clip, position, volume);
                return;
            }
            Instance.PlayInternal(clip, position, volume, pitch);
        }

        public static void Hover(Vector3 position) => PlayAt(Instance ? Instance.hover : null, position, 0.45f, Random.Range(0.97f, 1.04f));
        public static void Select(Vector3 position) => PlayAt(Instance ? Instance.select : null, position, 0.9f);
        public static void PanelOpen(Vector3 position) => PlayAt(Instance ? Instance.panelOpen : null, position, 0.7f);
        public static void PanelClose(Vector3 position) => PlayAt(Instance ? Instance.panelClose : null, position, 0.6f);
        public static void Button(Vector3 position) => PlayAt(Instance ? Instance.button : null, position, 0.7f);
        public static void ReturnHome(Vector3 position) => PlayAt(Instance ? Instance.returnHome : null, position, 0.6f);

        void PlayInternal(AudioClip clip, Vector3 position, float volume, float pitch)
        {
            var src = _pool[_next];
            _next = (_next + 1) % _pool.Count;
            src.transform.position = position;
            src.pitch = pitch;
            src.volume = volume * masterVolume;
            src.clip = clip;
            src.Play();
        }
    }
}
