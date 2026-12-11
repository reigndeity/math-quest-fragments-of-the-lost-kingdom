using MathQuest.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI.LevelMap
{
    /// <summary>
    /// The act's banner on the level map (LevelEnvironmentHolder): the banner picture, the title and the decoration over
    /// it. The level map calls Show with the act it is showing, so every act can have its own; whatever an act leaves
    /// empty keeps what the scene has. The title is the act's Banner Title, or its Area Name when that is empty. Edit
    /// them in Math Quest > Act Level Designer.
    /// Empty fields below are found by name among the children: Banner, Title and Overlay.
    /// </summary>
    public sealed class ActBannerView : MonoBehaviour
    {
        [SerializeField] private Image banner;
        [SerializeField] private TMP_Text title;
        [SerializeField] private Image overlay;

        /// <summary>Shows this act's banner, title and decoration.</summary>
        public void Show(ActResource act)
        {
            if (act == null)
            {
                return;
            }

            Find();
            if (banner != null && act.mapBanner != null)
            {
                banner.sprite = act.mapBanner;
            }

            if (overlay != null && act.mapBannerOverlay != null)
            {
                overlay.sprite = act.mapBannerOverlay;
            }

            if (title != null)
            {
                string text = !string.IsNullOrWhiteSpace(act.mapTitle) ? act.mapTitle : act.areaName;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    title.text = text;
                }

                if (act.mapTitleColor.a > 0f)
                {
                    title.color = act.mapTitleColor;
                }
            }
        }

        private void Find()
        {
            if (banner == null)
            {
                banner = Child<Image>("Banner");
            }

            if (title == null)
            {
                title = Child<TMP_Text>("Title");
            }

            if (overlay == null)
            {
                overlay = Child<Image>("Overlay");
            }
        }

        private T Child<T>(string childName) where T : Component
        {
            Transform child = transform.Find(childName);
            return child != null ? child.GetComponent<T>() : null;
        }
    }
}
