using System;
using MathQuest.Data;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Vfx
{
    /// <summary>
    /// The battle's background Images, back to front, under BattleCanvas > Environement. Each layer has its own Canvas
    /// (Override Sorting) so ambience can be drawn between them:
    /// Background-3 -40, Background-2 -30, FillerGround -20, Background-1 -10, Foreground 200.
    /// </summary>
    [Serializable]
    public sealed class BattleBackgroundLayers
    {
        public Image background3;
        public Image background2;
        public Image fillerGround;
        public Image background1;
        public Image foreground;

        /// <summary>Shows the act's sprites. A layer the act leaves empty keeps what the scene shows.</summary>
        public void Apply(ActResource act)
        {
            if (act == null)
            {
                return;
            }

            Set(background3, act.background3);
            Set(background2, act.background2);
            Set(fillerGround, act.fillerGround);
            Set(background1, act.background1);
            Set(foreground, act.foreground);
        }

        private static void Set(Image image, Sprite sprite)
        {
            if (image != null && sprite != null)
            {
                image.sprite = sprite;
            }
        }
    }
}
