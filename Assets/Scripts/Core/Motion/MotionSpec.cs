using System;
using System.Collections.Generic;
using DramaPuzzle.Core.Json;

namespace DramaPuzzle.Core.Motion
{
    public sealed class MotionLayer
    {
        public string Id, Name;
        /// <summary>[x,y,w,h] theo khung Figma (Y xuống); null nếu spec không có.</summary>
        public double[] Box;
        public readonly Dictionary<string, MotionTrack> Tracks = new Dictionary<string, MotionTrack>();
        public MotionTrack Track(string field) => Tracks.TryGetValue(field, out var t) ? t : null;
        public double Sample(string field, double t, double fallback) => Tracks.TryGetValue(field, out var tr) ? tr.Sample(t) : fallback;
    }

    public sealed class MotionFrame
    {
        public string Id, Name;
        public double Duration;
        public bool Loop;
        public readonly List<MotionLayer> Layers = new List<MotionLayer>();
        readonly Dictionary<string, MotionLayer> byId = new Dictionary<string, MotionLayer>();
        internal void Add(MotionLayer l) { Layers.Add(l); byId[l.Id] = l; }
        public MotionLayer Layer(string id) => id != null && byId.TryGetValue(id, out var l) ? l : null;
        public IEnumerable<MotionLayer> Named(string name) { foreach (var l in Layers) if (l.Name == name) yield return l; }
    }

    /// <summary>Đọc Assets/Content/Motion/motion_spec.json (schema drama-puzzle/motion_spec@1). Track không phải số (fill, visibility…) bị bỏ qua.</summary>
    public sealed class MotionSpec
    {
        public const string Schema = "drama-puzzle/motion_spec@1";
        readonly Dictionary<string, MotionFrame> frames = new Dictionary<string, MotionFrame>();
        public IEnumerable<MotionFrame> Frames => frames.Values;
        public int SkippedTracks { get; private set; }
        public int UnknownEasings { get; private set; }

        public MotionFrame Frame(string id) => id != null && frames.TryGetValue(id, out var f) ? f : null;
        public MotionLayer Layer(string frameId, string layerId) => Frame(frameId)?.Layer(layerId);
        public MotionTrack Track(string frameId, string layerId, string field) => Layer(frameId, layerId)?.Track(field);

        public static MotionSpec Parse(string json)
        {
            var root = JsonReader.Parse(json);
            var schema = root.Get("schema")?.AsString;
            if (schema != Schema) throw new FormatException($"motion_spec schema '{schema}' ≠ '{Schema}'");
            var spec = new MotionSpec();
            var arr = root.Get("frames");
            if (arr == null) return spec;
            foreach (var fn in arr.Items)
            {
                var f = new MotionFrame
                {
                    Id = fn.Get("id")?.AsString, Name = fn.Get("name")?.AsString,
                    Duration = fn.Get("duration")?.AsNumber ?? 0,
                    Loop = fn.Get("loop")?.Kind == JsonKind.Bool ? fn.Get("loop").AsBool : fn.Get("loop")?.AsString == "loop",
                };
                var layers = fn.Get("layers");
                if (layers != null)
                    foreach (var ln in layers.Items) f.Add(spec.ParseLayer(ln));
                if (f.Id != null) spec.frames[f.Id] = f;
            }
            return spec;
        }

        MotionLayer ParseLayer(JsonNode ln)
        {
            var l = new MotionLayer { Id = ln.Get("id")?.AsString, Name = ln.Get("name")?.AsString };
            var box = ln.Get("box");
            if (box != null && box.Kind == JsonKind.Array && box.Items.Count == 4)
                l.Box = new[] { box.Items[0].AsNumber, box.Items[1].AsNumber, box.Items[2].AsNumber, box.Items[3].AsNumber };
            var tracks = ln.Get("tracks");
            if (tracks == null) return l;
            foreach (var kv in tracks.Members)
            {
                var t = new List<double>(); var v = new List<double>(); var e = new List<string>();
                bool numeric = true;
                foreach (var kf in kv.Value.Items)
                {
                    if (kf.Items.Count < 2 || kf.Items[1].Kind != JsonKind.Number) { numeric = false; break; }
                    t.Add(kf.Items[0].AsNumber); v.Add(kf.Items[1].AsNumber);
                    var code = kf.Items.Count > 2 ? kf.Items[2].AsString : null;
                    MotionEasing.FromCode(code, out bool known);
                    if (!known) UnknownEasings++;
                    e.Add(code);
                }
                if (!numeric || t.Count == 0) { SkippedTracks++; continue; }
                try { l.Tracks[kv.Key] = new MotionTrack(kv.Key, t, v, e); }
                catch (ArgumentException) { SkippedTracks++; }
            }
            return l;
        }
    }
}
