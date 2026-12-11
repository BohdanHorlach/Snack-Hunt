using Assets.Scripts.Network;
using Assets.Scripts.Player.Controls;
using Fusion;
using UnityEngine;


namespace Assets.Scripts.Player.Movement
{
    /// <summary>
    /// Єдиний мережевий шар руху: бере введення з Fusion, перетворює на PlayerInputFrame
    /// і віддає медіатору. Рух симулює StateAuthority (хост) і передбачає InputAuthority (власний клієнт);
    /// фізику, її відкат і пересимуляцію веде NetworkRigidbody + RunnerSimulatePhysics.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerMovementNetwork : NetworkBehaviour
    {
        [SerializeField] private PlayerMotor _motor;

        private PlayerMovementMediator _mediator;

        [Networked] private NetworkButtons ButtonsPrevious { get; set; }
        [Networked] public MovementStateId State { get; private set; }
        [Networked] public MoveMode Mode { get; private set; }
        // Сила введення руху 0..1 (довжина MoveWorld): для анімацій, однакова на всіх клієнтах
        [Networked] public float MoveStrength { get; private set; }
        // Збільшується на кожен реальний стрибок: аніматор за зміною значення запускає тригер
        [Networked] public byte JumpCounter { get; private set; }


        private void Awake()
        {
            if (_motor == null)
                _motor = GetComponent<PlayerMotor>();

            _mediator = new PlayerMovementMediator(_motor);
        }


        public override void FixedUpdateNetwork()
        {
            // Хост симулює всіх, клієнт передбачає лише власного гравця (InputAuthority).
            // Чужі гравці на клієнті керуються тільки NetworkRigidbody (екстраполяція + корекція).
            if (!Object.HasStateAuthority && !Object.HasInputAuthority)
                return;

            // немає введення (гравець відпав у grace-періоді): гравітація й інерція все одно працюють
            if (!GetInput(out NetworkInputData input))
                input = default;

            // стан і попередні кнопки приходять із [Networked]: Fusion сам відкочує їх на пересимуляції
            _mediator.ForceState(State);

            PlayerInputFrame frame = input.ToFrame(ButtonsPrevious);
            ButtonsPrevious = input.Buttons;

            _mediator.Tick(frame, Runner.DeltaTime);

            MoveStrength = Mathf.Clamp01(frame.MoveWorld.magnitude);

            if (_mediator.Jumped)
                JumpCounter++;

            State = _mediator.StateId;
            Mode = _mediator.Mode;
        }
    }
}
