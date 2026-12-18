using System;
using UnityEngine;


namespace Assets.Scripts.Player.Animating
{
    [RequireComponent(typeof(Animator))]
    public class SteppedAnimator : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField, Range(4f, 60f)] private float _targetFps = 12f;

        // 0   — поза на початку кроку (систематичне запізнення)
        // 0.5 — округлення до найближчого
        // 1   — на крок уперед
        [SerializeField, Range(0f, 1f)] private float _lead = 0.5f;

        private float _accumulator;

        /// Спрацьовує після кожного кроку анімації (теж після ForceStep).
        /// Потрібна, щоб власний IK рук оновлювався разом з кроком, а не щокадру.
        public event Action Stepped;

        private float Step => 1f / _targetFps;

        private void Awake()
        {
            if(_animator == null)
                _animator = GetComponent<Animator>();

            _animator.enabled = false;
        }

        private void Start()
        {
            _animator.Update(Step * _lead); // одноразовий зсув фази
        }


        private void Update()
        {
            _accumulator += Time.deltaTime;

            while (_accumulator >= Step)
            {
                _animator.Update(Step);
                _accumulator -= Step;
                Stepped?.Invoke();
            }
        }


        /// Переприв'язує сітку кроків до поточного моменту
        /// і одразу показує нову позу.
        public void ForceStep()
        {
            _animator.Update(_accumulator + Step * _lead);
            _accumulator = 0f;
            Stepped?.Invoke();
        }

    }
}
