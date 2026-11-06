using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace VirtualMuseum
{
    /// <summary>
    /// Реєстр експозиції: список експонатів сцени, пошук за назвою/ключовими словами
    /// та статистика (кількість за категоріями, залами, найдавніший/найновіший експонат).
    /// </summary>
    public class MuseumRegistry : MonoBehaviour
    {
        public static MuseumRegistry Instance { get; private set; }

        public string museumName = "Віртуальний музей мистецтва та історії";
        public List<Exhibit> exhibits = new List<Exhibit>();

        void Awake()
        {
            Instance = this;
            exhibits.RemoveAll(e => e == null);
            if (exhibits.Count == 0)
                exhibits.AddRange(FindObjectsByType<Exhibit>(FindObjectsInactive.Exclude));
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public int Count => exhibits.Count;

        public IEnumerable<ExhibitData> AllData => exhibits.Where(e => e && e.data).Select(e => e.data);

        public Exhibit FindById(string id) => exhibits.FirstOrDefault(e => e && e.data && e.data.id == id);

        public Exhibit FindByQuery(string query) => exhibits.FirstOrDefault(e => e && e.data && e.data.Matches(query));

        public Dictionary<ExhibitCategory, int> CountByCategory() =>
            AllData.GroupBy(d => d.category).ToDictionary(g => g.Key, g => g.Count());

        public Dictionary<string, int> CountByHall() =>
            AllData.GroupBy(d => d.hall).ToDictionary(g => g.Key, g => g.Count());

        public ExhibitData Oldest => AllData.OrderBy(d => d.year).FirstOrDefault();
        public ExhibitData Newest => AllData.OrderByDescending(d => d.year).FirstOrDefault();

        /// <summary>Короткий текстовий звіт для табло статистики та голосового асистента.</summary>
        public string BuildStatisticsText(bool rich = true)
        {
            var sb = new StringBuilder();
            string b0 = rich ? "<b>" : "", b1 = rich ? "</b>" : "";
            sb.AppendLine($"Експонатів в експозиції: {b0}{Count}{b1}");
            foreach (var kv in CountByCategory().OrderByDescending(k => k.Value))
                sb.AppendLine($"  • {ExhibitData.GetCategoryName(kv.Key)}: {kv.Value}");
            var halls = CountByHall();
            sb.AppendLine($"Залів: {b0}{halls.Count}{b1}");
            foreach (var kv in halls)
                sb.AppendLine($"  • {kv.Key}: {kv.Value}");
            var oldest = Oldest;
            var newest = Newest;
            if (oldest) sb.AppendLine($"Найдавніший: {b0}{oldest.title}{b1} ({oldest.dateText})");
            if (newest) sb.AppendLine($"Наймолодший: {b0}{newest.title}{b1} ({newest.dateText})");
            return sb.ToString().TrimEnd();
        }
    }
}
