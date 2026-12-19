using Game.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed partial class MailPanelUI
    {
        /// <summary>
        /// Считывает сохранённую геометрию письма из редактируемых объектов сцены.
        /// </summary>
        private void ReadSceneLayout(MailLetterSceneLayout layout)
        {
            if (layout == null || !layout.HasContent) return;
            ReadRect(layout.portraitFrame, layout.Root, out portraitPosition, out portraitFrameSize);
            ReadRect(layout.portrait, layout.portraitFrame, out portraitOffset, out portraitSize);
            ReadRect(layout.sender, layout.Root, out senderPosition, out senderSize);
            ReadRect(layout.messageArea, layout.Root, out messagePosition, out messageSize);
            ReadRect(layout.claim, layout.Root, out claimPosition, out claimSize);
            ReadRect(layout.reply, layout.Root, out replyPosition, out replySize);
            ReadRect(layout.close, layout.Root, out closePosition, out closeSize);
            ReadRect(layout.attachment, layout.Root, out attachmentPosition, out attachmentSize);
            ReadRect(layout.productIcon, layout.attachment, out productIconPosition, out productIconSize);
            ReadRect(layout.sketchFrame, layout.messageScroll.content, out Vector2 sketchCenter, out sketchPreviewSize);
            Rect content = layout.messageScroll.content.rect;
            sketchTopOffset = Mathf.Max(0f, content.yMax - sketchCenter.y - sketchPreviewSize.y * 0.5f);
            sketchRightInset = content.xMax - sketchCenter.x - sketchPreviewSize.x * 0.5f;
            senderFontSize = layout.sender.GetComponent<TMP_Text>().fontSize;
            messageFontSize = layout.bodySide.fontSize;
            messageAlignment = layout.bodySide.alignment;
            messageLineSpacing = layout.bodySide.lineSpacing;
            messageParagraphSpacing = layout.bodySide.paragraphSpacing;
        }

        /// <summary>
        /// Переводит положение и размер прямоугольника в координаты указанного родителя.
        /// </summary>
        private static void ReadRect(RectTransform rect, RectTransform parent, out Vector2 position, out Vector2 size)
        {
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = parent.InverseTransformPoint(corners[0]);
            Vector2 max = parent.InverseTransformPoint(corners[2]);
            position = (min + max) * 0.5f;
            size = max - min;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Создаёт сохраняемые элементы предпросмотра тем же построителем, что используется в игре.
        /// </summary>
        public void CreateScenePreview(MailLetterSceneLayout layout)
        {
            panelSize = layout.Root.rect.size;
            if (theme != null)
            {
                font = theme.BodyFont;
                panelBackground = theme.letter;
                buttonBackground = theme.button;
            }
            BuildPanel();
            _reply.GetComponent<RectTransform>().anchoredPosition = replyPosition;
            RectTransform root = (RectTransform)_portraitFrame.transform.parent;
            GameObject listPanel = _list.parent.parent.gameObject;
            DestroyImmediate(listPanel);
            layout.portraitFrame = (RectTransform)_portraitFrame.transform;
            layout.portrait = _portrait.rectTransform;
            layout.sender = _sender.rectTransform;
            layout.messageArea = (RectTransform)_messageViewport.transform;
            layout.sketchFrame = _sketchFrame;
            layout.claim = (RectTransform)_claim.transform;
            layout.reply = (RectTransform)_reply.transform;
            layout.close = (RectTransform)_close.transform;
            layout.attachment = _attachment.rectTransform;
            layout.productIcon = _productIcon.rectTransform;
            layout.bodySide = _message;
            layout.bodyAbove = _messageAbove;
            layout.bodyBelow = _messageBelow;
            layout.bodyPortrait = _messageBesidePortrait;
            layout.messageScroll = _messageScroll;
            layout.sketchIcon = _sketchIcon;
            while (root.childCount > 0) root.GetChild(0).SetParent(layout.Root, false);
            DestroyImmediate(_panel);
            _panel = null;
            layout.portraitFrame.name = "Portrait frame — move and resize";
            layout.portrait.name = "Portrait — move and resize";
            layout.sender.name = "Sender — move and resize";
            layout.messageArea.name = "Message area — move and resize";
            layout.sketchFrame.name = "Sketch — move and resize";
            layout.claim.name = "Claim sketch — move and resize";
            layout.reply.name = "Reply — move and resize";
            layout.close.name = "Close — move and resize";
            layout.bodySide.name = "Body style — font and spacing";
            _messageContent.ForceUpdateRectTransforms();
            _selected = new Mailbox.Entry(layout.previewLetter);
            _view = View.Letter;
            SetMessage(layout.previewLetter.Message, layout.previewLetter.SketchItem != null
                ? layout.previewLetter.SketchItem.Icon : null);
            RenderScenePreview(layout);
        }

        /// <summary>
        /// Обновляет содержание макета без создания объектов и без изменения игрового компонента.
        /// </summary>
        public void RenderScenePreview(MailLetterSceneLayout layout)
        {
            ReadSceneLayout(layout);
            _message = layout.bodySide;
            _messageAbove = layout.bodyAbove;
            _messageBelow = layout.bodyBelow;
            _messageBesidePortrait = layout.bodyPortrait;
            _messageContent = layout.messageScroll.content;
            _messageScroll = layout.messageScroll;
            _sketchFrame = layout.sketchFrame;
            _sketchIcon = layout.sketchIcon;
            _view = View.Letter;
            _selected = new Mailbox.Entry(layout.previewLetter);
            foreach (TMP_Text label in new[] { _message, _messageAbove, _messageBelow, _messageBesidePortrait })
            {
                label.font = theme != null ? theme.BodyFont : font;
                label.fontSize = messageFontSize;
                label.lineSpacing = messageLineSpacing;
                label.paragraphSpacing = messageParagraphSpacing;
                label.alignment = messageAlignment;
            }
            TMP_Text senderLabel = layout.sender.GetComponent<TMP_Text>();
            senderLabel.enableAutoSizing = false;
            senderLabel.text = layout.previewLetter.SenderName;
            senderLabel.font = theme != null ? theme.TitleFont : font;
            foreach (RectTransform button in new[] { layout.claim, layout.reply, layout.close })
            {
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label == null) continue;
                label.font = theme != null ? theme.BodyFont : font;
                if (button != layout.close) label.fontSize = messageFontSize;
            }
            layout.portrait.GetComponent<Image>().sprite = layout.previewLetter.SenderPortrait;
            layout.portraitFrame.gameObject.SetActive(true);
            layout.claim.gameObject.SetActive(true);
            layout.reply.gameObject.SetActive(true);
            SetMessage(layout.previewLetter.Message, layout.previewLetter.SketchItem != null
                ? layout.previewLetter.SketchItem.Icon : null);
        }
#endif
    }
}
