using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DramaPuzzle.Core.Json;

namespace DramaPuzzle.Core.Economy
{
    public static class ProfileSerializer
    {
        static KeyValuePair<string, JsonNode> M(string k, JsonNode v) => new KeyValuePair<string, JsonNode>(k, v);
        static JsonNode Date(DateTime? d) => d.HasValue ? JsonNode.Str(d.Value.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture)) : JsonNode.Null();
        static JsonNode Strs(IEnumerable<string> xs) => JsonNode.Arr(xs.OrderBy(x => x, StringComparer.Ordinal).Select(JsonNode.Str));

        public static string ToJson(PlayerProfile p)
        {
            var a = p.Attempt;
            return JsonWriter.Write(JsonNode.Obj(new[]
            {
                M("formatVersion", JsonNode.Num(p.FormatVersion)),
                M("gold", JsonNode.Num(p.Gold)),
                M("tickets", JsonNode.Num(p.Tickets)),
                M("ticketRegenAnchorUtc", Date(p.TicketRegenAnchorUtc)),
                M("characterHints", JsonNode.Num(p.CharacterHints)),
                M("noteHints", JsonNode.Num(p.NoteHints)),
                M("hintsGranted", JsonNode.Bool(p.HintsGranted)),
                M("completed", Strs(p.Completed)),
                M("rewarded", Strs(p.Rewarded)),
                M("seriesUnlocked", Strs(p.SeriesUnlocked)),
                M("seriesRewarded", Strs(p.SeriesRewarded)),
                M("shame", JsonNode.Obj(p.Shame.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => M(kv.Key, JsonNode.Obj(new[]
                {
                    M("name", kv.Value.ShownName == null ? JsonNode.Null() : JsonNode.Str(kv.Value.ShownName)),
                    M("love", JsonNode.Num(kv.Value.Love)), M("egg", JsonNode.Num(kv.Value.Egg)), M("tomato", JsonNode.Num(kv.Value.Tomato)),
                    M("pasted", JsonNode.Bool(kv.Value.Pasted)), M("seen", JsonNode.Bool(kv.Value.Seen)),
                }))))),
                M("firstOpenDone", JsonNode.Bool(p.FirstOpenDone)),
                M("settings", JsonNode.Obj(new[] { M("music", JsonNode.Bool(p.Music)), M("sound", JsonNode.Bool(p.Sound)), M("vibration", JsonNode.Bool(p.Vibration)) })),
                M("removeAds", JsonNode.Bool(p.RemoveAds)),
                M("welcomePackBought", JsonNode.Bool(p.WelcomePackBought)),
                M("adTicketDay", JsonNode.Str(p.AdTicketDay)),
                M("adTicketCount", JsonNode.Num(p.AdTicketCount)),
                M("attempt", a == null ? JsonNode.Null() : JsonNode.Obj(new[]
                {
                    M("attemptId", JsonNode.Str(a.AttemptId)), M("levelId", JsonNode.Str(a.LevelId)),
                    M("entry", JsonNode.Str(a.Entry.ToString())), M("sessionJson", JsonNode.Str(a.SessionJson)),
                    M("metrics", WriteMetrics(a.Metrics)),
                })),
                M("ads", JsonNode.Obj(new[]
                {
                    M("winsSinceInterstitial", JsonNode.Num(p.Ads.WinsSinceInterstitial)),
                    M("lastInterstitialUtc", Date(p.Ads.LastInterstitialUtc)),
                    M("historyUtc", JsonNode.Arr(p.Ads.HistoryUtc.Select(d => Date(d)))),
                    M("lastRewardedUtc", Date(p.Ads.LastRewardedUtc)),
                    M("gameplaySeconds", JsonNode.Num(p.Ads.GameplaySeconds)),
                })),
            }));
        }

        public static PlayerProfile FromJson(string json)
        {
            var r = JsonReader.Parse(json);
            var p = new PlayerProfile
            {
                FormatVersion = Int(r, "formatVersion", 1),
                Gold = Int(r, "gold", EconomyConfig.StartGold),
                Tickets = Int(r, "tickets", EconomyConfig.StartTickets),
                TicketRegenAnchorUtc = ReadDate(r.Get("ticketRegenAnchorUtc")),
                CharacterHints = Int(r, "characterHints", 0),
                NoteHints = Int(r, "noteHints", 0),
                HintsGranted = Bool(r, "hintsGranted", false),
                FirstOpenDone = Bool(r, "firstOpenDone", false),
                RemoveAds = Bool(r, "removeAds", false),
                WelcomePackBought = Bool(r, "welcomePackBought", false),
                AdTicketDay = r.Get("adTicketDay")?.Kind == JsonKind.String ? r.Get("adTicketDay").AsString : null,
                AdTicketCount = Int(r, "adTicketCount", 0),
            };
            foreach (var n in r.Get("completed")?.Items ?? Array.Empty<JsonNode>()) if (n.Kind == JsonKind.String) p.Completed.Add(n.AsString);
            foreach (var n in r.Get("rewarded")?.Items ?? Array.Empty<JsonNode>()) if (n.Kind == JsonKind.String) p.Rewarded.Add(n.AsString);
            foreach (var n in r.Get("seriesUnlocked")?.Items ?? Array.Empty<JsonNode>()) if (n.Kind == JsonKind.String) p.SeriesUnlocked.Add(n.AsString);
            foreach (var n in r.Get("seriesRewarded")?.Items ?? Array.Empty<JsonNode>()) if (n.Kind == JsonKind.String) p.SeriesRewarded.Add(n.AsString);
            var shame = r.Get("shame");
            if (shame != null && shame.Kind == JsonKind.Object)
                foreach (var kv in shame.Members)
                {
                    var o = kv.Value;
                    if (o == null || o.Kind != JsonKind.Object) continue;
                    p.Shame[kv.Key] = new ShameRecord
                    {
                        ShownName = o.Get("name")?.Kind == JsonKind.String ? o.Get("name").AsString : null,
                        Love = Int(o, "love", 0), Egg = Int(o, "egg", 0), Tomato = Int(o, "tomato", 0),
                        Pasted = Bool(o, "pasted", false), Seen = Bool(o, "seen", false),
                    };
                }
            var st = r.Get("settings");
            if (st != null) { p.Music = Bool(st, "music", true); p.Sound = Bool(st, "sound", true); p.Vibration = Bool(st, "vibration", true); }
            var a = r.Get("attempt");
            if (a != null && a.Kind == JsonKind.Object)
                p.Attempt = new AttemptRecord
                {
                    AttemptId = a.Get("attemptId")?.AsString,
                    LevelId = a.Get("levelId")?.AsString,
                    Entry = Enum.TryParse(a.Get("entry")?.AsString, out EntryType e) ? e : EntryType.Ticket,
                    SessionJson = a.Get("sessionJson")?.Kind == JsonKind.String ? a.Get("sessionJson").AsString : null,
                    Metrics = ReadMetrics(a.Get("metrics")),
                };
            var ads = r.Get("ads");
            if (ads != null)
            {
                p.Ads.WinsSinceInterstitial = Int(ads, "winsSinceInterstitial", 0);
                p.Ads.LastInterstitialUtc = ReadDate(ads.Get("lastInterstitialUtc"));
                p.Ads.LastRewardedUtc = ReadDate(ads.Get("lastRewardedUtc"));
                p.Ads.GameplaySeconds = ads.Get("gameplaySeconds")?.AsNumber ?? 0;
                foreach (var n in ads.Get("historyUtc")?.Items ?? Array.Empty<JsonNode>()) { var d = ReadDate(n); if (d.HasValue) p.Ads.HistoryUtc.Add(d.Value); }
            }
            return p;
        }

        static JsonNode WriteMetrics(AttemptMetrics m) => m == null ? JsonNode.Null() : JsonNode.Obj(new[]
        {
            M("activeSeconds", JsonNode.Num(m.ActiveSeconds)), M("drops", JsonNode.Num(m.Drops)),
            M("correct", JsonNode.Num(m.Correct)), M("wrong", JsonNode.Num(m.Wrong)), M("misses", JsonNode.Num(m.Misses)),
            M("helps", JsonNode.Num(m.Helps)), M("continues", JsonNode.Num(m.Continues)),
            M("firstDrag", JsonNode.Bool(m.FirstDrag)), M("firstCorrect", JsonNode.Bool(m.FirstCorrect)),
            M("ready", JsonNode.Bool(m.Ready)), M("partial", JsonNode.Bool(m.Partial)),
        });

        static AttemptMetrics ReadMetrics(JsonNode m) => m?.Kind != JsonKind.Object ? null : new AttemptMetrics
        {
            ActiveSeconds = m.Get("activeSeconds")?.AsNumber ?? 0,
            Drops = Int(m, "drops", 0), Correct = Int(m, "correct", 0), Wrong = Int(m, "wrong", 0),
            Misses = Int(m, "misses", 0), Helps = Int(m, "helps", 0), Continues = Int(m, "continues", 0),
            FirstDrag = Bool(m, "firstDrag", false), FirstCorrect = Bool(m, "firstCorrect", false),
            Ready = Bool(m, "ready", false), Partial = Bool(m, "partial", false),
        };

        static int Int(JsonNode o, string k, int def) { var n = o.Get(k); return n != null && n.Kind == JsonKind.Number ? (int)n.AsNumber : def; }
        static bool Bool(JsonNode o, string k, bool def) { var n = o.Get(k); return n != null && n.Kind == JsonKind.Bool ? n.AsBool : def; }

        static DateTime? ReadDate(JsonNode n)
        {
            if (n == null || n.Kind != JsonKind.String) return null;
            return DateTime.TryParse(n.AsString, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d.ToUniversalTime() : (DateTime?)null;
        }
    }
}
