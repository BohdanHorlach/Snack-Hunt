using Assets.Scripts.General.Utils;
using Fusion;
using System;
using System.Threading.Tasks;
using UnityEngine;
using VContainer;


namespace Assets.Scripts.Network
{
    public class RoomConnector : MonoBehaviour
    {
        [SerializeField] private int _lobbySceneIndex = 1;

        private const int MAX_RECREATE_RETRIES = 5;
        private NetworkBootstrap _bootstrap;
        private bool _isConnecting;

        public event Action<string> OnError;
        public event Action OnConnecting;
        public event Action OnConnected;


        [Inject]
        public void Construct(NetworkBootstrap bootstrap)
        {
            _bootstrap = bootstrap;
            string message = _bootstrap.ConsumeDisconnectMessage();

            if (!string.IsNullOrEmpty(message))
                OnError?.Invoke(message);
        }



        private Task<StartGameResult> Connect(string roomCode, GameMode mode)
        {
            SceneRef scene = SceneRef.FromIndex(_lobbySceneIndex);
            return _bootstrap.StartGame(roomCode, scene, mode);
        }


        private async Task TryConnect(string roomCode, GameMode mode = GameMode.Client)
        {
            StartGameResult result = await Connect(roomCode, mode);

            if (result.Ok)
                return;

            if (mode == GameMode.Host)
            {
                int retries = 0;

                while (result.ShutdownReason == ShutdownReason.GameIdAlreadyExists && retries < MAX_RECREATE_RETRIES)
                {
                    retries++;
                    roomCode = CodeGenerator.GenerateCode();
                    result = await Connect(roomCode, mode);

                    if (result.Ok)
                        return;
                }

                throw new Exception("Failed to create room. Please try again.");
            }

            string error = result.ShutdownReason switch
            {
                ShutdownReason.GameNotFound => "Room not found",
                ShutdownReason.GameIsFull => "Room is full",
                _ => $"Failed to connect: {result.ErrorMessage}"
            };

            throw new Exception(error);
        }


        // Викликається з кнопки "Create Room"
        public async void CreateRoom()
        {
            if (_isConnecting)
                return;

            _isConnecting = true;
            OnConnecting?.Invoke();

            try
            {
                await TryConnect("111111"/*CodeGenerator.GenerateCode()*/, GameMode.Host);
                OnConnected?.Invoke();
            }
            catch (Exception error)
            {
                OnError?.Invoke(error.Message);
            }
            finally
            {
                _isConnecting = false;
            }
        }


        // Викликається з кнопки "Join Room" — передай roomCode з input field
        public async void JoinRoom(string roomCode)
        {
            if (_isConnecting || string.IsNullOrWhiteSpace(roomCode))
            {
                OnError?.Invoke("Invalid room code");
                return;
            }

            _isConnecting = true;
            OnConnecting?.Invoke();

            try
            {
                await TryConnect(roomCode.Trim().ToUpper());
                OnConnected?.Invoke();
            }
            catch (Exception error)
            {
                OnError?.Invoke(error.Message);
            }
            finally
            {
                _isConnecting = false;
            }
        }


        public void LeaveRoom()
        {
            _ = _bootstrap.LeaveSession();
        }
    }
}
