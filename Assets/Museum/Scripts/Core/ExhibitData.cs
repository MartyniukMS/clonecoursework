using UnityEngine;

namespace VirtualMuseum
{
    public enum ExhibitCategory
    {
        Painting,
        Sculpture,
        Weapon,
        Armor
    }

    /// <summary>
    /// Опис музейного експоната (дані, незалежні від сцени).
    /// Використовується інформаційною панеллю, гідом та (надалі) голосовим асистентом.
    /// </summary>
    [CreateAssetMenu(menuName = "Virtual Museum/Exhibit Data", fileName = "ExhibitData")]
    public class ExhibitData : ScriptableObject
    {
        [Header("Ідентифікація")]
        public string id;
        public string title;
        public string author;

        [Tooltip("Дата у вигляді тексту, напр. \"1503–1519\" або \"бл. 1831\"")]
        public string dateText;

        [Tooltip("Рік для сортування та статистики")]
        public int year;

        public ExhibitCategory category;
        public string hall;

        [Header("Опис")]
        public string technique;
        public string dimensions;
        public string location;

        [TextArea(2, 6)] public string shortDescription;
        [TextArea(4, 12)] public string fullDescription;

        [Tooltip("Текст, який промовляє віртуальний гід")]
        [TextArea(2, 8)] public string guideNarration;

        public string[] facts;

        [Tooltip("Ключові слова/синоніми для пошуку (у т.ч. голосового)")]
        public string[] keywords;

        [Header("Мультимедіа")]
        public Texture2D previewImage;
        public AudioClip narrationClip;

        public string CategoryName => GetCategoryName(category);

        public static string GetCategoryName(ExhibitCategory category)
        {
            switch (category)
            {
                case ExhibitCategory.Painting: return "Живопис";
                case ExhibitCategory.Sculpture: return "Скульптура";
                case ExhibitCategory.Weapon: return "Зброя";
                case ExhibitCategory.Armor: return "Обладунки";
                default: return category.ToString();
            }
        }

        public bool Matches(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return false;
            string q = query.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(title) && title.ToLowerInvariant().Contains(q)) return true;
            if (!string.IsNullOrEmpty(author) && author.ToLowerInvariant().Contains(q)) return true;
            if (keywords == null) return false;
            foreach (var k in keywords)
            {
                if (string.IsNullOrEmpty(k)) continue;
                string kk = k.ToLowerInvariant();
                if (kk.Contains(q) || q.Contains(kk)) return true;
            }
            return false;
        }
    }
}
