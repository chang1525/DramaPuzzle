using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Advertisements;

namespace DramaPuzzle.Game.Services
{
    /// <summary>Rewarded/Interstitial thật qua Unity Ads. Quảng cáo chưa tải được thì AdSimulator tự dùng màn giả lập.</summary>
    sealed class UnityAdsProvider : IUnityAdsInitializationListener, IUnityAdsLoadListener, IUnityAdsShowListener
    {
        readonly string rewardedId;
        readonly string interstitialId;
        readonly HashSet<string> ready = new HashSet<string>();
        Action<SimResult> pending;

        public UnityAdsProvider(string rewardedId, string interstitialId)
        {
            this.rewardedId = rewardedId;
            this.interstitialId = interstitialId;
        }

        public void Initialize(string gameId, bool testMode)
        {
            if (!Advertisement.isSupported) return;
            if (Advertisement.isInitialized) OnInitializationComplete();
            else Advertisement.Initialize(gameId, testMode, this);
        }

        public bool IsReady(string placementId)
        {
            if (ready.Contains(placementId)) return true;
            if (Advertisement.isInitialized) Advertisement.Load(placementId, this);
            return false;
        }

        public void Show(string placementId, Action<SimResult> done)
        {
            ready.Remove(placementId);
            pending = done;
            Advertisement.Show(placementId, this);
        }

        public void OnInitializationComplete()
        {
            Debug.Log("[UnityAds] Initialized");
            Advertisement.Load(rewardedId, this);
            Advertisement.Load(interstitialId, this);
        }

        public void OnInitializationFailed(UnityAdsInitializationError error, string message) =>
            Debug.LogWarning($"[UnityAds] Init failed: {error} - {message}");

        public void OnUnityAdsAdLoaded(string placementId)
        {
            ready.Add(placementId);
            Debug.Log($"[UnityAds] Loaded {placementId}");
        }

        public void OnUnityAdsFailedToLoad(string placementId, UnityAdsLoadError error, string message) =>
            Debug.LogWarning($"[UnityAds] Load failed {placementId}: {error} - {message}");

        public void OnUnityAdsShowStart(string placementId) => Debug.Log($"[UnityAds] Show {placementId}");

        public void OnUnityAdsShowClick(string placementId) { }

        public void OnUnityAdsShowFailure(string placementId, UnityAdsShowError error, string message)
        {
            Debug.LogWarning($"[UnityAds] Show failed {placementId}: {error} - {message}");
            Finish(placementId, SimResult.Error);
        }

        // Rewarded chỉ trả thưởng khi xem hết; Interstitial bỏ qua giữa chừng vẫn tính là đã hiện.
        public void OnUnityAdsShowComplete(string placementId, UnityAdsShowCompletionState state)
        {
            bool success = state == UnityAdsShowCompletionState.COMPLETED || placementId == interstitialId;
            Debug.Log($"[UnityAds] Closed {placementId}: {state}");
            Finish(placementId, success ? SimResult.Success : SimResult.Cancelled);
        }

        void Finish(string placementId, SimResult result)
        {
            var done = pending;
            pending = null;
            Advertisement.Load(placementId, this);
            done?.Invoke(result);
        }
    }
}
