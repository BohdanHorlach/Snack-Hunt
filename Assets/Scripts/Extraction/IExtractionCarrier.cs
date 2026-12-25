using UnityEngine;


namespace Assets.Scripts.Extraction
{
    /// <summary>
    /// Пристрій, який фізично забирає предмет із зони: кран із плитою, гелікоптер, люк, що завгодно.
    /// Нічого не знає ні про мережу, ні про очки — ExtractionPoint лише крутить йому прогрес.
    ///
    /// Увесь рух пристрою мусить бути чистою функцією від progress: тоді на всіх клієнтах
    /// він однаковий без жодної синхронізації трансформів, бо прогрес рахується з мережевого таймера.
    /// </summary>
    public interface IExtractionCarrier
    {
        /// <summary>Скільки секунд триває повний цикл витягування.</summary>
        float Duration { get; }

        /// <summary>
        /// На якому прогресі (0..1) предмет чіпляється до GrabPivot. До цього моменту він лежить
        /// там, де його впустили. Плита стоїть унизу й готова одразу - 0. Гелікоптер спершу летить
        /// до предмета - приблизно 0.4.
        /// </summary>
        float AttachProgress { get; }

        /// <summary>Точка, за яку пристрій тримає предмет. Предмет вирівнюється по ній один в один.</summary>
        Transform GrabPivot { get; }

        /// <summary>Пристрій вільний і готовий прийняти предмет.</summary>
        bool IsReady { get; }

        /// <summary>Початок циклу. Передається поза предмета, щоб пристрій міг підлетіти саме до нього.</summary>
        void Begin(Vector3 itemPosition, Quaternion itemRotation);

        /// <summary>Викликається щокадру, поки йде витягування. progress у межах 0..1.</summary>
        void SetProgress(float progress);

        /// <summary>Цикл завершено (або обірвано): повернутись у вихідний стан.</summary>
        void End();
    }
}
