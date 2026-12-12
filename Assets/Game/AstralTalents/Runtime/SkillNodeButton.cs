using System;
using UnityEngine;
using UnityEngine.UI;

namespace AstralTalents
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class SkillNodeButton : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image stamp, ornament, icon, outline, lockMark, costBackground;
        [SerializeField] private Image[] rankDots;
        [SerializeField] private Text costLabel;
        private string skillId;
        private Action<string> onSelected;

        public void Bind(string id, Action<string> select)
        {
            button.onClick.RemoveListener(OnClick);
            skillId = id;
            onSelected = select;
            button.onClick.AddListener(OnClick);
        }

        public void Apply(Presentation view)
        {
            stamp.sprite = view.Stamp;
            stamp.color = view.Face;
            ornament.sprite = view.Ornament;
            ornament.color = view.OrnamentColor;
            ornament.enabled = view.Ornament != null;
            icon.sprite = view.Icon;
            icon.color = view.Ink;
            outline.sprite = view.Outline;
            outline.color = view.Selection;
            outline.enabled = view.Selected;
            lockMark.enabled = view.Locked;
            costBackground.gameObject.SetActive(view.Cost.HasValue);
            if (view.Cost.HasValue)
            {
                costLabel.text = view.Cost.Value.ToString();
                costLabel.color = view.CostInk;
                costBackground.color = view.CostFill;
            }

            var root = (RectTransform)transform;
            root.sizeDelta = Vector2.one * (view.Radius * 2f + 30f);
            Place(stamp, Vector2.zero, Vector2.one * view.Radius * 2f);
            Place(ornament, Vector2.zero, Vector2.one * view.Radius * 2f);
            Place(outline, Vector2.zero, Vector2.one * (view.Radius + 4f) * 2f);
            Place(icon, new Vector2(0f, 1.6f), Vector2.one * view.IconSize);
            Place(lockMark, new Vector2(view.Radius * .62f, view.Radius * .56f), Vector2.one * 12f);
            Place(costBackground, new Vector2(view.Radius + 10f, -6f), new Vector2(16f, 18f));
            for (int i = 0; i < rankDots.Length; i++)
            {
                Image dot = rankDots[i];
                dot.enabled = i < view.MaxRank;
                dot.sprite = i < view.Rank ? view.FilledDot : view.EmptyDot;
                dot.color = i < view.Rank ? view.Gold : view.Ink;
                Place(dot, new Vector2((i - (view.MaxRank - 1) * .5f) * 8.5f, -view.Radius * .98f - 6.6f),
                    Vector2.one * 5.2f);
            }
        }

        private void OnClick() => onSelected?.Invoke(skillId);

        private void OnDestroy()
        {
            if (button != null)
                button.onClick.RemoveListener(OnClick);
        }

        private static void Place(Graphic graphic, Vector2 position, Vector2 size)
        {
            graphic.rectTransform.anchoredPosition = position;
            graphic.rectTransform.sizeDelta = size;
        }

        public struct Presentation
        {
            public Sprite Icon, Stamp, Ornament, Outline, FilledDot, EmptyDot;
            public Color Face, Ink, OrnamentColor, Selection, CostFill, CostInk, Gold;
            public int Rank, MaxRank;
            public int? Cost;
            public float Radius, IconSize;
            public bool Locked, Selected;
        }
    }
}
