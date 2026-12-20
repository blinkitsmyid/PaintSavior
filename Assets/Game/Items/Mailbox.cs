using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Audio;

namespace Game.Items
{
    /// <summary>
    /// Хранит поступившие письма и сообщает интерфейсу о запросе открытия почты.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Mailbox : MonoBehaviour
    {
        [Header("Mail")]
        [SerializeField] private MailLetter[] startingLetters;

        [Header("Audio")]
        [SerializeField] private AudioCue mailReceivedCue;
        [SerializeField] private AudioService audioService;

        /// <summary>
        /// Хранит состояние конкретного полученного письма независимо от его шаблона.
        /// </summary>
        public sealed class Entry
        {
            public MailLetter Letter { get; }
            public bool SketchClaimed { get; internal set; }
            public bool ReplySent { get; internal set; }
            public string SentMessage { get; internal set; }

            /// <summary>
            /// Создаёт запись для одного доставленного письма.
            /// </summary>
            internal Entry(MailLetter letter)
            {
                Letter = letter;
            }
        }

        private readonly List<Entry> _letters = new List<Entry>();

        public IReadOnlyList<Entry> Letters => _letters;
        public bool HasMail => _letters.Count > 0;
        public event Action MailChanged;

        /// <summary>
        /// Загружает начальные письма без звука доставки при запуске сцены.
        /// </summary>
        private void Awake()
        {
            if (audioService == null && mailReceivedCue != null)
            {
                audioService = FindFirstObjectByType<AudioService>();
            }

            if (startingLetters == null)
            {
                return;
            }

            foreach (MailLetter letter in startingLetters)
            {
                if (letter != null)
                {
                    _letters.Add(new Entry(letter));
                }
            }
        }

        /// <summary>
        /// Воспроизводит звук при наличии писем, загруженных вместе со сценой.
        /// </summary>
        private void Start()
        {
            if (HasMail && audioService != null)
            {
                audioService.TryPlay(mailReceivedCue, transform.position);
            }
        }

        /// <summary>
        /// Добавляет новое письмо и при необходимости воспроизводит звук его доставки.
        /// </summary>
        public bool Receive(MailLetter letter, bool playNotificationSound = true)
        {
            if (letter == null)
            {
                return false;
            }

            _letters.Add(new Entry(letter));
            MailChanged?.Invoke();
            if (playNotificationSound && audioService != null)
            {
                audioService.TryPlay(mailReceivedCue, transform.position);
            }

            return true;
        }

        /// <summary>
        /// Отмечает получение эскиза, сохраняя письмо в списке.
        /// </summary>
        public bool MarkSketchClaimed(Entry entry)
        {
            if (entry == null || !_letters.Contains(entry) || entry.SketchClaimed)
            {
                return false;
            }

            entry.SketchClaimed = true;
            MailChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Передаёт готовый заказ из инвентаря и сохраняет отправленный ответ один раз.
        /// </summary>
        public bool TrySendReply(Entry entry, ItemInventory inventory, string message)
        {
            if (entry == null || !_letters.Contains(entry) || entry.ReplySent ||
                entry.Letter == null || inventory == null || string.IsNullOrWhiteSpace(message))
            {
                return false;
            }

            ItemDefinition product = entry.Letter.CompletedProduct;
            int amount = entry.Letter.RequiredAmount;
            if (!CanFulfill(entry.Letter, inventory, out Color32 color))
            {
                return false;
            }

            entry.ReplySent = true;
            if (!inventory.TryConsumeItem(product, amount, color))
            {
                entry.ReplySent = false;
                return false;
            }

            entry.SentMessage = message;
            MailChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Проверяет наличие готового заказа и выбирает цвет списываемого предмета.
        /// </summary>
        public static bool CanFulfill(MailLetter letter, ItemInventory inventory, out Color32 color)
        {
            color = default;
            if (letter == null || inventory == null || letter.CompletedProduct == null) return false;
            ItemDefinition product = letter.CompletedProduct;
            if (product.UsesColorVariant && letter.AcceptAnyColor)
                return inventory.TryFindColor(product, letter.RequiredAmount, out color);

            color = letter.ProductColor;
            return inventory.HasItem(product, letter.RequiredAmount, color);
        }
    }
}
