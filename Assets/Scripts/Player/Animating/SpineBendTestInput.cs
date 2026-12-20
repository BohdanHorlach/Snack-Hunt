using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;


namespace Assets.Scripts.Player.Animating
{
    /// <summary>
    /// ТИМЧАСОВО, лише для перевірки нахилу в редакторі. Читає клавіатуру напряму,
    /// повз InputReader і повз мережу, тож на чужих клієнтах нахилу не буде видно.
    ///
    /// Коли нахил піде в гру, цей компонент видаляється: справжнім джерелом стане
    /// [Networked]-прапорець "несу на спині", який читатиме PlayerAnimatorDriver,
    /// так само як він читає Mode і JumpCounter.
    /// </summary>
    public class SpineBendTestInput : MonoBehaviour
    {
        [SerializeField] private SpineBend _bend;
        [SerializeField] private Key _key = Key.R;

        [Tooltip("On - the key toggles the bend. Off - the bend holds while the key is held down.")]
        [SerializeField] private bool _toggle;


        private void Reset()
        {
            _bend = GetComponent<SpineBend>();
        }


        private void Update()
        {
            if (_bend == null)
                return;

            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
                return;

            KeyControl button = keyboard[_key];

            if (_toggle)
            {
                if (button.wasPressedThisFrame)
                    _bend.SetBend(!_bend.IsBent);

                return;
            }

            _bend.SetBend(button.isPressed);
        }
    }
}
