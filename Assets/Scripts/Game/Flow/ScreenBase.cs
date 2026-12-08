using System;
using System.Collections;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>Màn phủ cả khung 1080×2340, hiện/ẩn bằng fade (CanvasGroup). Dựng bằng code lúc Play.</summary>
    public abstract class ScreenBase : MonoBehaviour
    {
        protected CanvasGroup Group { get; private set; }
        public bool IsShown => gameObject.activeSelf && Group != null && Group.alpha > 0.01f;

        protected static T Create<T>(string name, Transform parent) where T : ScreenBase
        {
            var rt = Ui.Stretch(name, parent);
            var s = rt.gameObject.AddComponent<T>();
            s.Group = rt.gameObject.AddComponent<CanvasGroup>();
            rt.gameObject.SetActive(false);
            return s;
        }

        public void Show(float fade = 0.25f)
        {
            gameObject.SetActive(true);
            StopAllCoroutines();
            Group.interactable = Group.blocksRaycasts = true;
            if (fade <= 0f) { Group.alpha = 1f; OnShown(); return; }
            Group.alpha = 0f;
            StartCoroutine(FadeIn(fade));
        }

        IEnumerator FadeIn(float fade)
        {
            yield return Tween.Fade(Group, 1f, fade);
            OnShown();
        }

        public void Hide(float fade = 0.25f, Action onHidden = null)
        {
            if (gameObject.activeSelf && fade > 0f && gameObject.activeInHierarchy)
            {
                StopAllCoroutines();
                Group.interactable = Group.blocksRaycasts = false;
                StartCoroutine(FadeOut(fade, onHidden));
                return;
            }
            gameObject.SetActive(false);
            onHidden?.Invoke();
        }

        IEnumerator FadeOut(float fade, Action onHidden)
        {
            yield return Tween.Fade(Group, 0f, fade);
            gameObject.SetActive(false);
            onHidden?.Invoke();
        }

        protected virtual void OnShown() { }
    }
}
