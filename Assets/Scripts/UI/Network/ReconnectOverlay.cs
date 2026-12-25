using Assets.Scripts.Network;
using TMPro;
using UnityEngine;
using VContainer;


namespace Assets.Scripts.UI.Network
{
    public class ReconnectOverlay : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _label;

        private NetworkBootstrap _bootstrap;

        
        [Inject]
        public void Construct(NetworkBootstrap bootstrap)
        {
            _bootstrap = bootstrap;
        }


        private void OnEnable()
        {
            _bootstrap.OnReconnectStatus += OnStatus;
            _panel.SetActive(false);
        }


        private void OnDisable()
        {
            _bootstrap.OnReconnectStatus -= OnStatus;
        }


        private void OnStatus(string message)
        {
            bool show = !string.IsNullOrEmpty(message);
            _panel.SetActive(show);

            if (show)
                _label.text = message;
        }
    }
}
