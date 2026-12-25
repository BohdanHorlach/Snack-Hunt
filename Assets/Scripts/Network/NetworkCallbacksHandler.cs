using Assets.Scripts.Lobby;
using Fusion;
using Fusion.Sockets;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;


namespace Assets.Scripts.Network
{
    public class NetworkCallbacksHandler : MonoBehaviour, INetworkRunnerCallbacks
    {
        [SerializeField] private float _reconnectGraceSeconds = 45f;

        private readonly Dictionary<PlayerRef, string> _tokenByPlayer = new Dictionary<PlayerRef, string>();
        private readonly Dictionary<string, NetworkObject> _objectByToken = new Dictionary<string, NetworkObject>();
        private readonly Dictionary<string, Coroutine> _graceByToken = new Dictionary<string, Coroutine>();

        private NetworkBootstrap _bootstrap;
        private PlayerSpawner _spawner;

        [Inject]
        public void Construct(NetworkBootstrap networkBootstrap, PlayerSpawner spawner)
        {
            _bootstrap = networkBootstrap;
            _spawner = spawner;
        }


        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (!runner.IsServer)
                return;

            string token = GetToken(runner, player);

            // гравець повернувся — повертаємо старий об'єкт
            if (token != null && _objectByToken.TryGetValue(token, out NetworkObject existing) && existing != null)
            {
                CancelGrace(token);
                existing.AssignInputAuthority(player);
                runner.SetPlayerObject(player, existing);
                _tokenByPlayer[player] = token;

                Debug.Log($"<color=cyan>[NetworkCallbacksHandler]</color> Player {player} reconnected");
                return;
            }

            Debug.Log($"<color=cyan>[NetworkCallbacksHandler]</color> Player {player} joined — spawning");
            NetworkObject spawned = _spawner.Spawn(runner, player);

            if (token != null && spawned != null)
            {
                _tokenByPlayer[player] = token;
                _objectByToken[token] = spawned;
            }
        }


        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (!runner.IsServer)
                return;

            if (ReadyManager.Instance != null)
                ReadyManager.Instance.RemovePlayer(player);

            if (_reconnectGraceSeconds > 0f &&
                _tokenByPlayer.Remove(player, out string token) &&
                _objectByToken.TryGetValue(token, out NetworkObject obj) &&
                obj != null)
            {
                obj.RemoveInputAuthority();
                _graceByToken[token] = StartCoroutine(DespawnAfterGrace(runner, token, obj));
                return;
            }

            _tokenByPlayer.Remove(player);
            _spawner.Despawn(runner, player);
        }


        private IEnumerator DespawnAfterGrace(NetworkRunner runner, string token, NetworkObject obj)
        {
            yield return new WaitForSeconds(_reconnectGraceSeconds);

            _graceByToken.Remove(token);
            _objectByToken.Remove(token);

            if (runner != null && runner.IsRunning && obj != null)
                runner.Despawn(obj);
        }


        private void CancelGrace(string token)
        {
            if (_graceByToken.Remove(token, out Coroutine routine) && routine != null)
                StopCoroutine(routine);
        }


        private static string GetToken(NetworkRunner runner, PlayerRef player)
        {
            byte[] raw = runner.GetPlayerConnectionToken(player);
            return raw == null || raw.Length == 0 ? null : Convert.ToBase64String(raw);
        }


        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            input.Set(LocalInputSampler.Sample());
        }


        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            Debug.Log($"<color=cyan>[NetworkCallbacksHandler]</color> OnShutdown: {shutdownReason}");

            _bootstrap.HandleRunnerShutdown(runner, shutdownReason);
        }


        public void OnSceneLoadDone(NetworkRunner runner)
        {
            Debug.Log($"<color=cyan>[NetworkCallbacksHandler]</color> OnSceneLoadDone: {SceneManager.GetActiveScene().name}");
        }


        public void OnSceneLoadStart(NetworkRunner runner)
        {
            Debug.Log("<color=cyan>[NetworkCallbacksHandler]</color> Scene load started");
        }


        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    }
}
