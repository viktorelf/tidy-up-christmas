using System;
using System.Collections.Generic;
using TidyUp.Items;
using UnityEngine;

namespace TidyUp.Game
{
    /// <summary>
    /// Counts how many items of each department already stand on their shelves.
    /// Total = all PickupItems of that department in the scene.
    /// When everything is placed, tells GameFlow the shop is done.
    /// </summary>
    [DisallowMultipleComponent]
    public class ShopProgress : MonoBehaviour
    {
        public class DepartmentStat
        {
            public DepartmentDefinition Department;
            public int Placed;
            public int Total;
            public bool IsDone => Total > 0 && Placed >= Total;
        }

        [Tooltip("Departments in display order. Departments not listed here are added automatically.")]
        [SerializeField] private List<DepartmentDefinition> departments = new List<DepartmentDefinition>();
        [SerializeField] private string departmentDoneMessage = "Отдел «{0}» в полном порядке!";

        private readonly List<DepartmentStat> _stats = new List<DepartmentStat>();
        private bool _started;

        public IReadOnlyList<DepartmentStat> Stats => _stats;
        public int PlacedTotal { get; private set; }
        public int ItemsTotal { get; private set; }
        public bool AllPlaced => ItemsTotal > 0 && PlacedTotal >= ItemsTotal;

        public event Action Changed;

        private void OnEnable()
        {
            PickupItem.AnyStateChanged += OnItemChanged;
            if (_started) Recount(false);
        }

        private void OnDisable()
        {
            PickupItem.AnyStateChanged -= OnItemChanged;
        }

        private void Start()
        {
            _started = true;
            Recount(false); // items register in OnEnable, so by Start they are all known
        }

        private void OnItemChanged(PickupItem item) => Recount(item != null && item.IsPlaced);

        public void Recount(bool announce)
        {
            var oldDone = new HashSet<DepartmentDefinition>();
            foreach (var s in _stats)
                if (s.IsDone) oldDone.Add(s.Department);

            _stats.Clear();
            var lookup = new Dictionary<DepartmentDefinition, DepartmentStat>();
            foreach (var d in departments)
            {
                if (d == null || lookup.ContainsKey(d)) continue;
                var stat = new DepartmentStat { Department = d };
                lookup[d] = stat;
                _stats.Add(stat);
            }

            PlacedTotal = 0;
            ItemsTotal = 0;
            foreach (PickupItem item in PickupItem.All)
            {
                DepartmentDefinition d = item.Department;
                if (d == null) continue;
                if (!lookup.TryGetValue(d, out var stat))
                {
                    stat = new DepartmentStat { Department = d };
                    lookup[d] = stat;
                    _stats.Add(stat);
                }
                stat.Total++;
                ItemsTotal++;
                if (item.IsPlaced)
                {
                    stat.Placed++;
                    PlacedTotal++;
                }
            }

            if (departments.Count == 0) _stats.Sort((a, b) => a.Department.SortOrder.CompareTo(b.Department.SortOrder));

            if (announce)
            {
                foreach (var s in _stats)
                    if (s.IsDone && !oldDone.Contains(s.Department) && !AllPlaced)
                        GameMessages.Show(string.Format(departmentDoneMessage, s.Department.DisplayName));
            }

            Changed?.Invoke();

            if (AllPlaced && GameFlow.Instance != null && GameFlow.Instance.Phase == GamePhase.Playing)
                GameFlow.Instance.Complete();
        }
    }
}
