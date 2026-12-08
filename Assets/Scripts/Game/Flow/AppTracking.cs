using System.Diagnostics;
using System.IO;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Game.Save;
using DramaPuzzle.Game.Services;
using UnityEngine;

namespace DramaPuzzle.Game.Flow
{
    public sealed partial class AppFlow
    {
        GameTracking tracking;
        Stopwatch startupClock;
        string shopSource;

        void InitTracking()
        {
            string root = Application.persistentDataPath;
            bool hadProfile = !freshProfileOnPlay && File.Exists(Path.Combine(root, ProfileStore.FileName));
            string channel = freshProfileOnPlay || Application.isEditor || UnityEngine.Debug.isDebugBuild ? "qa" : "demo";
            tracking = new GameTracking(Path.Combine(root, "Tracking"), channel, Application.version, freshProfileOnPlay, hadProfile);
            gameplay.Tracking = tracking;
            gameplay.TrackingModalOpen = () => quit.IsOpen || help.IsOpen || outOfTickets.IsOpen || removeAds.IsOpen || settings.IsOpen;
            if (ads != null) ads.Tracking = tracking;
            wallet.ResourceChanged += OnResourceChanged;
        }

        void StartupLoaded(string destination)
        {
            tracking.Record("startup_load_result", ("result", "success"), ("route", destination),
                ("elapsed_ms", startupClock.ElapsedMilliseconds));
        }

        void OnResourceChanged(string asset, int delta, int balance, string reason, AttemptRecord attempt, string content)
        {
            bool endingReward = reason == "expose_drama" || reason == "let_it_go";
            var scope = endingReward || (attempt != null && attempt.AttemptId == gameplay.TrackingAttemptId)
                ? gameplay.TrackingContext : null;
            tracking.Record("resource_change", scope, new (string, object)[]
            {
                ("resource", asset), ("amount_delta", delta), ("balance_after", balance), ("reason", reason),
                ("attempt_id", attempt?.AttemptId), ("level_id", attempt?.LevelId ?? (endingReward ? content : null)),
                ("content_id", endingReward ? null : content),
            });
        }

        void OnApplicationPause(bool paused)
        {
            if (tracking == null || tracking.Backgrounded == paused) return;
            tracking.Backgrounded = paused;
            tracking.Record(paused ? "app_background" : "app_resume");
            gameplay.TrackCheckpoint(paused ? "background" : "foreground");
        }

        void OnApplicationQuit()
        {
            if (tracking == null) return;
            if (!tracking.Backgrounded) gameplay.TrackCheckpoint("background");
            tracking.Record("app_quit");
        }

        void TrackScreen(string screen, string source = null) =>
            tracking.Record("screen_open", ("screen", screen), ("entry_source", source));

        void TrackSeries(string action, SeriesDef series, params (string key, object value)[] extra)
        {
            var context = new (string, object)[]
            {
                ("action", action), ("series_id", series.Id), ("episodes_done", SeriesProgress.DoneCount(series, wallet.Profile)),
                ("episodes_total", series.LevelIds.Count), ("gold_balance", wallet.Profile.Gold), ("price_gold", series.Price),
            };
            tracking.Record("series_action", context, extra);
        }
    }
}
