using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace NewWorld.UI
{
    /// <summary>
    /// Factoría unificada de controles visuales pixel-art para mantener coherencia estética
    /// entre el HUD de juego, el Menú Principal, Crear Mundo y el Cajón de Mundos.
    /// </summary>
    public class PixelUIStyle
    {
        public const int PixelScale = 3;

        public Sprite BarFrame { get; }
        public Sprite SlotNormal { get; }
        public Sprite SlotSelected { get; }

        public static readonly Color32 GoldText = new Color32(255, 232, 148, 255);
        public static readonly Color32 CreamText = new Color32(244, 240, 228, 255);
        public static readonly Color32 MutedText = new Color32(180, 186, 202, 255);

        public PixelUIStyle(Sprite barFrame, Sprite slotNormal, Sprite slotSelected)
        {
            BarFrame = barFrame;
            SlotNormal = slotNormal;
            SlotSelected = slotSelected;
        }

        public VisualElement CreateFramePanel(int paddingHorizontal, int paddingVertical)
        {
            VisualElement panel = new VisualElement();
            panel.pickingMode = PickingMode.Position;
            panel.style.paddingLeft = paddingHorizontal;
            panel.style.paddingRight = paddingHorizontal;
            panel.style.paddingTop = paddingVertical;
            panel.style.paddingBottom = paddingVertical;

            if (BarFrame != null)
            {
                float ppuCompensation = BarFrame.pixelsPerUnit / 100f;
                panel.style.backgroundImage = new StyleBackground(BarFrame);
                panel.style.unitySliceLeft = 6;
                panel.style.unitySliceRight = 6;
                panel.style.unitySliceTop = 6;
                panel.style.unitySliceBottom = 6;
                panel.style.unitySliceScale = PixelScale * ppuCompensation;
            }
            else
            {
                panel.style.backgroundColor = new Color(0.12f, 0.13f, 0.18f, 0.94f);
            }

            return panel;
        }

        public VisualElement CreateButton(
            string text,
            Action onClick,
            out Label label,
            bool highlighted = false,
            bool enabled = true,
            int fontSize = 13,
            int padH = 12,
            int padV = 7)
        {
            VisualElement btn = new VisualElement();
            btn.pickingMode = PickingMode.Position;
            btn.style.paddingLeft = padH;
            btn.style.paddingRight = padH;
            btn.style.paddingTop = padV;
            btn.style.paddingBottom = padV;
            btn.style.alignItems = Align.Center;
            btn.style.justifyContent = Justify.Center;
            btn.style.opacity = enabled ? 1f : 0.45f;

            ApplyButtonFrame(btn, highlighted);

            Color32 textColor = highlighted ? GoldText : CreamText;
            label = CreateLabel(text, fontSize, textColor);
            label.pickingMode = PickingMode.Ignore;
            btn.Add(label);

            if (enabled)
            {
                btn.RegisterCallback<ClickEvent>(_ =>
                {
                    NewWorld.Core.AudioManager.Instance?.PlayClick();
                    onClick?.Invoke();
                });
                btn.RegisterCallback<PointerEnterEvent>(_ => ApplyButtonFrame(btn, useGold: true));
                btn.RegisterCallback<PointerLeaveEvent>(_ => ApplyButtonFrame(btn, useGold: highlighted));
            }

            return btn;
        }

        public void ApplyButtonFrame(VisualElement element, bool useGold)
        {
            Sprite sprite = useGold && SlotSelected != null ? SlotSelected : SlotNormal;
            if (sprite != null)
            {
                float ppuCompensation = sprite.pixelsPerUnit / 100f;
                element.style.backgroundImage = new StyleBackground(sprite);
                element.style.unitySliceLeft = 4;
                element.style.unitySliceRight = 4;
                element.style.unitySliceTop = 4;
                element.style.unitySliceBottom = 4;
                element.style.unitySliceScale = 2f * ppuCompensation;
                element.style.backgroundColor = Color.clear;
            }
            else
            {
                element.style.backgroundColor = useGold
                    ? new Color(0.75f, 0.56f, 0.18f, 1f)
                    : new Color(0.22f, 0.25f, 0.32f, 1f);
            }
        }

        public void ApplyExactSlotSprite(VisualElement element, bool selected)
        {
            Sprite sprite = selected ? SlotSelected : SlotNormal;
            if (sprite != null)
            {
                element.style.backgroundImage = new StyleBackground(sprite);
                element.style.unitySliceLeft = 0;
                element.style.unitySliceRight = 0;
                element.style.unitySliceTop = 0;
                element.style.unitySliceBottom = 0;
                element.style.backgroundColor = Color.clear;
            }
            else
            {
                element.style.backgroundColor = selected
                    ? new Color(0.92f, 0.72f, 0.24f, 1f)
                    : new Color(0.18f, 0.20f, 0.26f, 0.95f);
            }
        }

        public static Label CreateLabel(string text, int fontSize, Color32 color)
        {
            Label lbl = new Label(text);
            lbl.style.fontSize = fontSize;
            lbl.style.color = new StyleColor((Color)color);
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.textShadow = new TextShadow
            {
                offset = new Vector2(1.5f, 1.5f),
                blurRadius = 0f,
                color = new Color(0.05f, 0.05f, 0.08f, 0.95f)
            };
            return lbl;
        }

        public static TextField CreatePixelTextField(string initialValue, int maxLength = 24)
        {
            TextField field = new TextField
            {
                value = initialValue,
                maxLength = maxLength
            };
            field.style.minWidth = 180;
            field.style.marginRight = 8;

            field.RegisterCallback<AttachToPanelEvent>(_ => StyleInnerTextInput(field, focused: false));
            field.RegisterCallback<FocusInEvent>(_ => StyleInnerTextInput(field, focused: true));
            field.RegisterCallback<FocusOutEvent>(_ => StyleInnerTextInput(field, focused: false));
            StyleInnerTextInput(field, focused: false);
            return field;
        }

        private static void StyleInnerTextInput(TextField field, bool focused)
        {
            VisualElement input = field.Q("unity-text-input");
            if (input == null)
            {
                return;
            }

            input.style.backgroundColor = focused
                ? new Color(0.20f, 0.23f, 0.32f, 1f)
                : new Color(0.15f, 0.17f, 0.24f, 1f);
            input.style.color = new StyleColor((Color)GoldText);
            input.style.fontSize = 14;
            input.style.unityFontStyleAndWeight = FontStyle.Bold;
            input.style.paddingLeft = 8;
            input.style.paddingRight = 8;
            input.style.paddingTop = 5;
            input.style.paddingBottom = 5;

            TextElement textElement = input.Q<TextElement>();
            if (textElement != null)
            {
                textElement.style.color = new StyleColor((Color)GoldText);
                textElement.style.unityFontStyleAndWeight = FontStyle.Bold;
            }

            Color borderCol = focused
                ? new Color(0.92f, 0.72f, 0.24f, 1f)
                : new Color(0.54f, 0.42f, 0.26f, 1f);
            input.style.borderLeftColor = borderCol;
            input.style.borderRightColor = borderCol;
            input.style.borderTopColor = borderCol;
            input.style.borderBottomColor = borderCol;
            input.style.borderLeftWidth = 2;
            input.style.borderRightWidth = 2;
            input.style.borderTopWidth = 2;
            input.style.borderBottomWidth = 2;
            input.style.borderTopLeftRadius = 0;
            input.style.borderTopRightRadius = 0;
            input.style.borderBottomLeftRadius = 0;
            input.style.borderBottomRightRadius = 0;
        }
    }
}
