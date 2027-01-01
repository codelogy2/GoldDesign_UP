using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
namespace GoldDesign.Core
{
    public sealed class Record
    {
        public string Action, Path, BaseSha256, NewSha256;
        public long? BaseBytes, NewBytes;
    }
    public static class Manifest
    {
        static readonly string[] Fields = { "Action", "Path", "BaseBytes", "NewBytes", "BaseSha256", "NewSha256" };
        public static List<Record> Parse(string json)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
            var array = serializer.DeserializeObject(json.TrimStart('\uFEFF')) as object[];
            Require(array != null && array.Length > 0, "Manifest must be a non-empty array");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<Record>();
            foreach (object item in array)
            {
                var d = item as Dictionary<string, object>;
                Require(d != null && d.Count == 6, "Each record needs exactly six fields");
                foreach (var f in Fields) Require(d.ContainsKey(f), "Missing field " + f);
                var r = new Record {
                    Action = d["Action"] as string, Path = d["Path"] as string,
                    BaseBytes = Size(d["BaseBytes"]), NewBytes = Size(d["NewBytes"]),
                    BaseSha256 = Hash(d["BaseSha256"]), NewSha256 = Hash(d["NewSha256"]) };
                r.Path = Paths.Normalize(r.Path);
                Require(seen.Add(r.Path), "Duplicate path " + r.Path);
                bool hasBase = r.BaseSha256 != null && r.BaseBytes != null;
                bool noBase = r.BaseSha256 == null && r.BaseBytes == null;
                bool hasNew = r.NewSha256 != null && r.NewBytes != null;
                bool noNew = r.NewSha256 == null && r.NewBytes == null;
                if (r.Action == "ADD") Require(noBase && hasNew, "Bad ADD " + r.Path);
                else if (r.Action == "DELETE") Require(hasBase && noNew, "Bad DELETE " + r.Path);
                else if (r.Action == "REPLACE" || r.Action == "UNCHANGED") Require(hasBase && hasNew, "Bad record " + r.Path);
                else Require(false, "Unknown Action");
                result.Add(r);
            }
            return result;
        }
        static long? Size(object v)
        {
            if (v == null) return null;
            Require((v is int || v is long) && Convert.ToInt64(v) >= 0, "Size must be a non-negative integer");
            return Convert.ToInt64(v);
        }
        static string Hash(object v)
        {
            if (v == null) return null;
            var s = v as string;
            Require(s != null && Regex.IsMatch(s, @"\A[0-9a-fA-F]{64}\z"), "Bad SHA-256");
            return s.ToLowerInvariant();
        }
        static void Require(bool ok, string message) { if (!ok) throw new FormatException(message); }
    }
}
