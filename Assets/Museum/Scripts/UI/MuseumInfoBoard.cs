using TMPro;
using UnityEngine;

namespace VirtualMuseum
{
    /// <summary>Табло у лобі: назва музею та статистика експозиції, обчислена під час запуску.</summary>
    public class MuseumInfoBoard : MonoBehaviour
    {
        public TMP_Text titleText;
        public TMP_Text statsText;

        void Start()
        {
            var reg = MuseumRegistry.Instance;
            if (!reg) return;
            if (titleText) titleText.text = reg.museumName;
            if (statsText) statsText.text = reg.BuildStatisticsText();
        }
    }
}
