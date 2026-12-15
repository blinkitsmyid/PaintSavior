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

        private readonly List<MailLetter> _letters = new List<MailLetter>();

        public IReadOnlyList<MailLetter> Letters => _letters;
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
                    _letters.Add(letter);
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
        /// Добавляет новое письмо и воспроизводит звук доставки через аудиосервис.
        /// </summary>
        public bool Receive(MailLetter letter)
        {
            if (letter == null)
            {
                return false;
            }

            _letters.Add(letter);
            MailChanged?.Invoke();
            if (audioService != null)
            {
                audioService.TryPlay(mailReceivedCue, transform.position);
            }

            return true;
        }

        /// <summary>
        /// Удаляет письмо после успешного получения эскиза игроком.
        /// </summary>
        public bool RemoveLetter(MailLetter letter)
        {
            if (!_letters.Remove(letter))
            {
                return false;
            }

            MailChanged?.Invoke();
            return true;
        }
    }
}
