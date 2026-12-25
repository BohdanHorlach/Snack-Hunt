using System;
using Assets.Scripts.General;
using Assets.Scripts.Items;
using Fusion;
using Fusion.Addons.Physics;
using UnityEngine;


namespace Assets.Scripts.Extraction
{
    /// <summary>
    /// Точка евакуації: ловить вільний предмет у своєму тригері й віддає його пристрою
    /// витягування (плита, гелікоптер), а в кінці циклу деспавнить і повідомляє про здачу.
    ///
    /// Єдине джерело правди - хост. Клієнти нічого не вирішують: вони лише читають
    /// мережевий стан (який предмет і скільки лишилось до кінця) і з нього виводять
    /// анімацію пристрою. Сам політ не синхронізується: він однаковий у всіх,
    /// бо є чистою функцією від прогресу.
    ///
    /// Порядок виконання 250: після HoldableItemSync (150), який у своєму LateUpdate
    /// намагається виставити позу предмета по руках. Під час витягування рук немає,
    /// тож він нічого не робить, і останнє слово лишається за нами.
    /// </summary>
    [DefaultExecutionOrder(250)]
    public class ExtractionPoint : NetworkBehaviour
    {
        [Tooltip("Trigger that watches for dropped items. Its mask must contain the item layer.")]
        [SerializeField] private ObjectFinderByMask _finder;

        [Tooltip("Component implementing IExtractionCarrier: FenceLiftCarrier, HelicopterCarrier, etc.")]
        [SerializeField] private MonoBehaviour _carrierSource;

        [Tooltip("Seconds before the point can take another item.")]
        [SerializeField, Min(0f)] private float _cooldown = 0.5f;

        // Id предмета, який зараз забирають; default = точка вільна
        [Networked] private NetworkId CapturedItem { get; set; }

        // Лишилось до кінця циклу
        [Networked] private TickTimer ExtractTimer { get; set; }

        // Де предмет лежав у момент захоплення: по ній гелікоптер рахує, куди підлітати.
        // Мережеве, щоб у всіх клієнтів траєкторія була та сама
        [Networked] private Vector3 CapturePosition { get; set; }

        [Networked] private TickTimer CooldownTimer { get; set; }

        private IExtractionCarrier _carrier;

        // що ми вже показали локально: по розбіжності з мережевим станом ловимо початок і кінець циклу
        private NetworkId _shownItem;
        private bool _attached;

        /// <summary>Хост віддав предмет: сюди чіпляй нарахування очок. Викликається до деспавна.</summary>
        public event Action<HoldableItemSync> ItemExtracted;

        public bool IsBusy => CapturedItem.IsValid;


        private void Awake()
        {
            if (_finder == null)
                _finder = GetComponentInChildren<ObjectFinderByMask>();

            _carrier = _carrierSource as IExtractionCarrier;

            if (_carrier == null)
                Debug.LogError($"{name}: carrier source does not implement IExtractionCarrier.", this);
        }


        private void OnValidate()
        {
            if (_carrierSource != null && _carrierSource is not IExtractionCarrier)
            {
                Debug.LogWarning($"{name}: {_carrierSource.GetType().Name} is not an IExtractionCarrier.", this);
                _carrierSource = null;
            }
        }


        // ---------- Рішення (тільки хост) ----------

        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority || _carrier == null)
                return;

            // пристрій мусить знати про початок циклу ДО того, як ми почнемо тягти на нього предмет
            SyncCarrierState();

            if (CapturedItem.IsValid)
            {
                AdvanceExtraction();
                return;
            }

            if (!CooldownTimer.ExpiredOrNotRunning(Runner))
                return;

            TryCapture();
        }


        private void TryCapture()
        {
            if (_finder == null || !_carrier.IsReady)
                return;

            var detected = _finder.Detected;

            for (int i = 0; i < detected.Count; i++)
            {
                Transform candidate = detected[i];

                if (candidate == null)
                    continue;

                // колайдер може бути дочірнім об'єктом предмета
                HoldableItemSync sync = candidate.GetComponentInParent<HoldableItemSync>();

                if (sync == null || sync.Object == null || !sync.Object.IsValid)
                    continue;

                // предмет ще в чиїхось руках: чекаємо, поки відпустять
                if (sync.HolderCount > 0)
                    continue;

                if (!TryLock(sync))
                    continue;

                CapturedItem = sync.Object.Id;
                CapturePosition = sync.transform.position;
                ExtractTimer = TickTimer.CreateFromSeconds(Runner, _carrier.Duration);
                return;
            }
        }


        /// <summary>
        /// Забирає всі слоти предмета на себе. Побічний ефект навмисний: предмет стає
        /// "піднятим", тож HoldableItemSync вимикає йому колайдери й фізику, і жоден гравець
        /// уже не вчепиться - перевіряти це окремо не треба.
        ///
        /// Тримачем записується сама точка евакуації. PlayerCarrier за цим Id не знайдеться,
        /// і весь код поз та розривів просто мовчки пропускає такий слот.
        /// </summary>
        private bool TryLock(HoldableItemSync sync)
        {
            int slots = sync.Item.SlotCount;
            int taken = 0;

            for (int slot = 0; slot < slots; slot++)
                if (sync.TryOccupy(slot, Object.Id))
                    taken++;

            if (taken == slots)
                return true;

            // хтось устиг ухопитися між нашими викликами: відкочуємо своє й пробуємо наступний тік
            for (int slot = 0; slot < slots; slot++)
                sync.Release(slot, Object.Id);

            return false;
        }


        private void AdvanceExtraction()
        {
            if (!Runner.TryFindObject(CapturedItem, out NetworkObject itemObject))
            {
                // предмет зник сам: цикл обриваємо, пристрій повертається на місце
                ClearCapture();
                return;
            }

            HoldableItemSync sync = itemObject.GetComponentInChildren<HoldableItemSync>();

            if (sync == null)
            {
                ClearCapture();
                return;
            }

            if (ExtractTimer.Expired(Runner))
            {
                ItemExtracted?.Invoke(sync);
                ClearCapture();
                Runner.Despawn(itemObject);
                return;
            }

            // поза предмета всередині симуляції: NetworkRigidbody знімає стан у AfterTick,
            // тож писати її в LateUpdate пізно - у знімок вона вже не потрапить
            if (Progress < _carrier.AttachProgress || _carrier.GrabPivot == null)
                return;

            Transform pivot = _carrier.GrabPivot;

            if (!_attached)
            {
                _attached = true;

                // стрибок предмета на пивот: через Teleport, інакше Render протягне його
                // крізь півлокації по інтерполяції
                if (itemObject.TryGetComponent(out NetworkRigidbody body))
                    body.Teleport(pivot.position, pivot.rotation);
                else
                    sync.Item.SetBodyPose(pivot.position, pivot.rotation);

                return;
            }

            sync.Item.SetBodyPose(pivot.position, pivot.rotation);
        }


        private void ClearCapture()
        {
            CapturedItem = default;
            ExtractTimer = default;
            CooldownTimer = TickTimer.CreateFromSeconds(Runner, _cooldown);
        }


        // ---------- Візуал (усі клієнти) ----------

        public override void Spawned()
        {
            // пізній гравець міг зайти посеред циклу: піднімаємо пристрій у поточну фазу
            SyncCarrierState();
        }


        private void LateUpdate()
        {
            if (Object == null || !Object.IsValid || _carrier == null)
                return;

            SyncCarrierState();

            if (!CapturedItem.IsValid)
                return;

            float progress = Progress;
            _carrier.SetProgress(progress);

            if (progress < _carrier.AttachProgress || _carrier.GrabPivot == null)
                return;

            // предмет веде пивот: на хості це дублює симуляцію, зате на клієнтах прибирає
            // відставання на тік, яке інакше видно як дрижання вантажу під клешнею
            if (!Runner.TryFindObject(CapturedItem, out NetworkObject itemObject))
                return;

            HoldableItemSync sync = itemObject.GetComponentInChildren<HoldableItemSync>();

            if (sync != null)
                sync.Item.ApplyPose(_carrier.GrabPivot.position, _carrier.GrabPivot.rotation);
        }


        /// <summary>Ловить початок і кінець циклу по зміні мережевого стану, однаково на всіх клієнтах.</summary>
        private void SyncCarrierState()
        {
            if (CapturedItem.Equals(_shownItem))
                return;

            _shownItem = CapturedItem;
            _attached = false;

            if (CapturedItem.IsValid)
                _carrier.Begin(CapturePosition, Quaternion.identity);
            else
                _carrier.End();
        }


        private float Progress
        {
            get
            {
                if (!CapturedItem.IsValid)
                    return 0f;

                float remaining = ExtractTimer.RemainingTime(Runner) ?? 0f;
                return Mathf.Clamp01(1f - remaining / Mathf.Max(_carrier.Duration, 0.01f));
            }
        }
    }
}
