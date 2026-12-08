using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DramaPuzzle.Core.Json;
using UnityEngine;

namespace DramaPuzzle.Game.Services
{
    internal sealed class GameTracking
    {
        readonly string path;
        readonly string playerId;
        readonly string sessionId = NewId();
        readonly string channel;
        readonly string version;
#if UNITY_ANDROID && !UNITY_EDITOR
        readonly FirebaseGameTracking firebase;
#endif
        int sequence;
        bool warned;

        public bool Backgrounded { get; set; }

        public GameTracking(string directory, string channel, string version, bool ephemeral, bool existingProfile)
        {
            this.channel = channel;
            this.version = version;
            path = Path.Combine(directory, "tracking-" + channel + ".jsonl");
            playerId = NewId();
            bool first = true;
            try
            {
                Directory.CreateDirectory(directory);
                if (!ephemeral)
                {
                    var identity = Path.Combine(directory, "tracking-" + channel + ".id");
                    if (File.Exists(identity) && Guid.TryParseExact(File.ReadAllText(identity).Trim(), "N", out var saved))
                    {
                        playerId = saved.ToString("N");
                        first = false;
                    }
                    else File.WriteAllText(identity, playerId);
                }
            }
            catch (Exception ex) when (IsFileError(ex)) { Warn(ex); }

#if UNITY_ANDROID && !UNITY_EDITOR
            firebase = new FirebaseGameTracking(channel);
#endif
            if (first) Record(existingProfile ? "tracking_initialized" : "first_open");
            Record("session_start");
        }

        public static string NewId() => Guid.NewGuid().ToString("N");

        public void Record(string name, params (string key, object value)[] fields) => Record(name, null, fields);

        public void Record(string name, IReadOnlyList<(string key, object value)> context,
            (string key, object value)[] fields)
        {
            var data = new Dictionary<string, JsonNode>();
            if (context != null)
                foreach (var (key, value) in context)
                    if (value != null) data[key] = Node(value);
            foreach (var (key, value) in fields)
                if (value != null) data[key] = Node(value);

            var eventId = NewId();
            var row = JsonNode.Obj(new Dictionary<string, JsonNode>
            {
                ["schema_version"] = JsonNode.Num(1),
                ["event_name"] = JsonNode.Str(name),
                ["event_id"] = JsonNode.Str(eventId),
                ["player_id"] = JsonNode.Str(playerId),
                ["session_id"] = JsonNode.Str(sessionId),
                ["event_index"] = JsonNode.Num(++sequence),
                ["timestamp_utc"] = JsonNode.Str(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)),
                ["build_channel"] = JsonNode.Str(channel),
                ["app_version"] = JsonNode.Str(version),
                ["params"] = JsonNode.Obj(data),
            });
            try { File.AppendAllText(path, JsonWriter.Write(row, pretty: false) + "\n"); }
            catch (Exception ex) when (IsFileError(ex)) { Warn(ex); }
#if UNITY_ANDROID && !UNITY_EDITOR
            firebase.Record(name, eventId, data);
#endif
        }

        static JsonNode Node(object value)
        {
            switch (value)
            {
                case bool flag: return JsonNode.Bool(flag);
                case int number: return JsonNode.Num(number);
                case long number: return JsonNode.Num(number);
                case double number: return JsonNode.Num(number);
                case Enum kind: return JsonNode.Str(kind.ToString().ToLowerInvariant());
                default: return JsonNode.Str(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
        }

        static bool IsFileError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException;

        void Warn(Exception ex)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning("[Tracking] Local journal unavailable: " + ex.GetType().Name);
        }
    }
}
