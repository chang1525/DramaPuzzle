using System;
using System.Collections;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Services
{
    public enum SimResult { Success, Cancelled, Error }

    /// <summary>
    /// Bộ giả lập Rewarded/Interstitial/IAP cho bản test (GDD §6, §9: adapter có test provider).
    /// Chọn kết quả ở Inspector; khi chạy hiện màn "TEST AD" che mọi thao tác rồi trả kết quả đúng một lần.
    /// </summary>
    public sealed class AdSimulator : MonoBehaviour
    {
        public SimResult rewardedResult = SimResult.Success;
        public SimResult interstitialResult = SimResult.Success;
        public SimResult purchaseResult = SimResult.Success;
        [Min(0f)] public float fakeDuration = 1.2f;
        public RectTransform overlayParent;

        [Header("Giá hiển thị · checkout mô phỏng")]
        [SerializeField] string welcomePrice = "₱59";
        [SerializeField] string welcomeListPrice = "₱149";
        [SerializeField] string[] goldPackPrices = { "₱29", "₱59", "₱129", "₱249", "₱499", "₱999" };

        [Header("Unity Ads · tắt useUnityAds để chỉ dùng màn giả lập")]
        [SerializeField] bool useUnityAds = true;
        [SerializeField] bool unityAdsTestMode = true;
        [Tooltip("Chỉ để demo: hiện Interstitial sau mọi lần thắng, bỏ qua luật GDD §6.1. Tắt khi không demo.")]
        public bool demoAlwaysInterstitial = true;
        [SerializeField] string androidGameId = "800496303";
        [SerializeField] string rewardedPlacement = "BP_Rewarded_Android";
        [SerializeField] string interstitialPlacement = "BP_Interstitial_Android";

        UnityAdsProvider unityAds;
        bool simulatedAd = true;

        void Start()
        {
            if (!useUnityAds) return;
            unityAds = new UnityAdsProvider(rewardedPlacement, interstitialPlacement);
            unityAds.Initialize(androidGameId, unityAdsTestMode);
        }

        public string WelcomePrice => welcomePrice;
        public string WelcomeListPrice => welcomeListPrice;
        public string GoldPackPrice(int index) =>
            goldPackPrices != null && index >= 0 && index < goldPackPrices.Length ? goldPackPrices[index] : null;

        public bool Busy { get; private set; }
        internal GameTracking Tracking { get; set; }

        internal void RewardOffer(string placement, (string key, object value)[] context, bool available = true) =>
            AdEvent("ad_offer_shown", "rewarded", placement, null, context, ("available", available));

        internal void RewardResult(string placement, string request, string resource, int amount,
            (string key, object value)[] context) =>
            AdEvent("ad_reward_result", "rewarded", placement, request, context,
                ("resource", resource), ("amount", amount), ("granted", amount > 0));

        public void ShowRewarded(string placement, Action<SimResult> done) => ShowRewarded(placement, null, (result, _) => done?.Invoke(result));
        public void ShowInterstitial(Action<SimResult> done) => ShowInterstitial(null, (result, _) => done?.Invoke(result));
        public void Purchase(string productId, Action<SimResult> done) => Purchase(productId, null, null, (result, _) => done?.Invoke(result));

        internal void ShowRewarded(string placement, (string key, object value)[] context, Action<SimResult, string> done) =>
            ShowAd("rewarded", placement, "REWARDED · " + placement, rewardedResult, context, done);

        internal void ShowInterstitial((string key, object value)[] context, Action<SimResult, string> done) =>
            ShowAd("interstitial", "level_win", "INTERSTITIAL", interstitialResult, context, done);

        internal void Purchase(string productId, string source, (string key, object value)[] context, Action<SimResult, string> done)
        {
            if (Busy) return;
            string request = GameTracking.NewId();
            void Record(string name, object result = null) =>
                Tracking?.Record(name, context, new (string, object)[]
                {
                    ("product_id", productId), ("entry_source", source), ("request_id", request),
                    ("simulated", true), ("result", result),
                });
            Record("purchase_start");
            StartCoroutine(Play("PURCHASE · " + productId, purchaseResult, result =>
            {
                Record("purchase_result", result);
                done?.Invoke(result, request);
            }));
        }

        void ShowAd(string format, string placement, string label, SimResult result,
            (string key, object value)[] context, Action<SimResult, string> done)
        {
            if (Busy) return;
            string request = GameTracking.NewId();
            string unityId = format == "rewarded" ? rewardedPlacement : interstitialPlacement;
            bool real = unityAds != null && unityAds.IsReady(unityId);
            simulatedAd = !real;
            if (format == "rewarded") AdEvent("ad_offer_click", format, placement, request, context);
            AdEvent("ad_request", format, placement, request, context);
            void Closed(SimResult finished)
            {
                AdEvent("ad_closed", format, placement, request, context, ("result", finished));
                done?.Invoke(finished, request);
            }
            if (real)
            {
                Busy = true;
                var cover = Cover("Unity Ads Cover");
                unityAds.Show(unityId, finished =>
                {
                    Destroy(cover.gameObject);
                    Busy = false;
                    Closed(finished);
                });
            }
            else StartCoroutine(Play(label, result, Closed));
            AdEvent("ad_show_result", format, placement, request, context,
                ("result", real ? "unity_ads_shown" : "test_overlay_shown"));
        }

        RectTransform Cover(string name)
        {
            var parent = overlayParent != null ? overlayParent : (RectTransform)transform;
            var root = Ui.Stretch(name, parent);
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0, 0, 0, 0.9f);
            bg.raycastTarget = true;
            return root;
        }

        void AdEvent(string name, string format, string placement, string request,
            (string key, object value)[] context, params (string key, object value)[] data)
        {
            if (Tracking == null) return;
            var fields = new (string, object)[data.Length + 4];
            fields[0] = ("ad_format", format);
            fields[1] = ("ad_placement", placement);
            fields[2] = ("request_id", request);
            fields[3] = ("simulated", simulatedAd);
            data.CopyTo(fields, 4);
            Tracking.Record(name, context, fields);
        }

        IEnumerator Play(string label, SimResult result, Action<SimResult> done)
        {
            Busy = true;
            var root = Cover("Test Ad Overlay");
            var t = Ui.Text("Label", root, $"TEST AD\n{label}\n→ {result}", 540, 1050, 900, TextStyles.Bold, 56, Color.white, 4f, 1.3f, true, 300);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0, 1);
            Debug.Log($"[AdSimulator] {label} → {result}");
            yield return new WaitForSecondsRealtime(fakeDuration);
            Destroy(root.gameObject);
            Busy = false;
            done?.Invoke(result);
        }
    }
}
