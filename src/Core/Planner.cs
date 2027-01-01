using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace GoldDesign.Core
{
    public enum Kind { Create, Replace, Delete }
    public sealed class Operation { public Kind Kind; public string Path, OldSha, NewSha; public long NewBytes; }
    public sealed class Plan
    {
        public readonly List<Operation> Operations = new List<Operation>();
        public readonly List<string> Conflicts = new List<string>(); // block the whole update
        public readonly List<string> Kept = new List<string>();      // reported only
        public bool CanApply { get { return Conflicts.Count == 0; } }
    }
    public static class Planner
    {
        // history: union of all earlier versions of THIS platform (path -> known lower-case hashes).
        public static Plan Build(string root, IList<Record> records, bool full, IDictionary<string, HashSet<string>> history)
        {
            var known = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in history) known[Paths.Normalize(pair.Key)] = new HashSet<string>(pair.Value, StringComparer.OrdinalIgnoreCase);
            var plan = new Plan();
            foreach (var r in records)
            {
                if (full && r.Action != "ADD") throw new FormatException("Full manifest must contain only ADD");
                var file = Paths.Under(root, r.Path);
                var current = Paths.HashOf(file);
                if (Directory.Exists(file)) { plan.Conflicts.Add(r.Path); continue; }
                if (Paths.IsProtected(r.Path))
                {
                    if (r.Action == "ADD" && current == null) Add(plan, Kind.Create, r, null);
                    else plan.Kept.Add(r.Path);
                    continue;
                }
                bool isKnown = current != null && known.ContainsKey(r.Path) && known[r.Path].Contains(current);
                if (r.Action == "DELETE")
                {
                    if (current == null) continue;
                    if (current == r.BaseSha256 || isKnown) Add(plan, Kind.Delete, r, current);
                    else plan.Kept.Add(r.Path);
                }
                else if (current == r.NewSha256) continue;
                else if (r.Action == "ADD" && current == null) Add(plan, Kind.Create, r, null);
                else if (r.Action == "ADD" && full && isKnown) Add(plan, Kind.Replace, r, current);
                else if (r.Action == "REPLACE" && current == r.BaseSha256) Add(plan, Kind.Replace, r, current);
                else plan.Conflicts.Add(r.Path);
            }
            if (!full) return plan;
            var target = new HashSet<string>(records.Select(r => r.Path), StringComparer.OrdinalIgnoreCase);
            foreach (var pair in known.Where(k => !target.Contains(k.Key) && !Paths.IsProtected(k.Key)))
            {
                var current = Paths.HashOf(Paths.Under(root, pair.Key));
                if (current == null) continue;
                if (pair.Value.Contains(current)) plan.Operations.Add(new Operation { Kind = Kind.Delete, Path = pair.Key, OldSha = current });
                else plan.Kept.Add(pair.Key);
            }
            return plan;
        }
        static void Add(Plan plan, Kind kind, Record r, string old)
        {
            plan.Operations.Add(new Operation { Kind = kind, Path = r.Path, OldSha = old, NewSha = r.NewSha256, NewBytes = r.NewBytes ?? 0 });
        }
    }
}
