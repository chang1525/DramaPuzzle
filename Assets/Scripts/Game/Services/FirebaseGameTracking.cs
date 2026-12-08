#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using DramaPuzzle.Core.Json;
using Firebase;
using Firebase.Analytics;
using UnityEngine;

namespace DramaPuzzle.Game.Services
{
    internal sealed class FirebaseGameTracking
    {
        const string ProjectId = "drama-puzzle-bubble-gossip";
        const string PackageId = "com.bubblegossip.dramapuzzle";
        const int StartupEventLimit = 128;
        const int ParameterLimit = 25;

        readonly string channel;
        readonly Queue<PendingEvent> startupEvents = new Queue<PendingEvent>();
        bool ready, disabled, warned;

        readonly struct PendingEvent
        {
            public readonly string Name;
            public readonly string Id;
            public readonly IReadOnlyDictionary<string, JsonNode> Fields;

            public PendingEvent(string name, string id, IReadOnlyDictionary<string, JsonNode> fields)
            {
                Name = name;
                Id = id;
                Fields = fields;
            }
        }

        public FirebaseGameTracking(string channel)
        {
            this.channel = channel;
            Initialize();
        }

        async void Initialize()
        {
            try
            {
                var status = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (status != DependencyStatus.Available)
                {
                    Disable("Dependencies " + status);
                    return;
                }

                if (Application.identifier != PackageId || FirebaseApp.DefaultInstance.Options.ProjectId != ProjectId)
                {
                    FirebaseAnalytics.SetAnalyticsCollectionEnabled(false);
                    Disable("Android package or Firebase project did not match Bubble Gossip");
                    return;
                }

                ready = true;
                while (startupEvents.Count > 0) Send(startupEvents.Dequeue());
            }
            catch (Exception ex)
            {
                Disable("Initialization failed: " + ex.GetType().Name);
            }
        }

        public void Record(string name, string id, IReadOnlyDictionary<string, JsonNode> fields)
        {
            if (disabled || name == "first_open" || name == "session_start") return;
            var item = new PendingEvent(name, id, fields);
            if (ready) Send(item);
            else if (startupEvents.Count < StartupEventLimit) startupEvents.Enqueue(item);
            else Warn("Startup event limit reached");
        }

        void Send(PendingEvent item)
        {
            try
            {
                var parameters = new List<Parameter>(Math.Min(ParameterLimit, item.Fields.Count + 2))
                {
                    new Parameter("event_id", item.Id),
                    new Parameter("build_channel", channel),
                };

                foreach (var entry in item.Fields)
                {
                    if (parameters.Count >= ParameterLimit)
                    {
                        Warn("Event parameter limit reached: " + item.Name);
                        break;
                    }

                    var node = entry.Value;
                    switch (node.Kind)
                    {
                        case JsonKind.Bool:
                            parameters.Add(new Parameter(entry.Key, node.AsBool ? 1L : 0L));
                            break;
                        case JsonKind.Number:
                            var number = node.AsNumber;
                            parameters.Add(number == Math.Truncate(number) && number >= -9007199254740991d && number <= 9007199254740991d
                                ? new Parameter(entry.Key, (long)number)
                                : new Parameter(entry.Key, number));
                            break;
                        case JsonKind.String:
                            parameters.Add(new Parameter(entry.Key, node.AsString));
                            break;
                    }
                }

                // "app_background" là tên Firebase giữ riêng nên bị từ chối; chỉ đổi khi gửi lên Firebase.
                var name = item.Name == "app_background" ? "game_background" : item.Name;
                FirebaseAnalytics.LogEvent(name, parameters.ToArray());
            }
            catch (Exception ex)
            {
                Warn("Event logging failed: " + ex.GetType().Name);
            }
        }

        void Disable(string reason)
        {
            disabled = true;
            startupEvents.Clear();
            Warn(reason);
        }

        void Warn(string message)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning("[Bubble Gossip Firebase] " + message);
        }
    }
}
#endif

