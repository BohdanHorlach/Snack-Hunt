using Fusion;
using System;
using UnityEngine;


namespace Assets.Scripts.Lobby
{
    /// <summary>
    /// NetworkBehaviour на об'єкті в лобі-сцені.
    /// Хост стежить за готовністю всіх гравців і кидає подію OnAllPlayersReady.
    /// </summary>
    public class ReadyManager : NetworkBehaviour
    {
        [Networked, Capacity(4)] private NetworkArray<NetworkBool> ReadyStates { get; }
        [Networked] private int PlayerCount { get; set; }

        public event Action OnAllPlayersReady;

        public static ReadyManager Instance { get; private set; }


        private void Awake()
        {
            Instance = this;
        }


        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }


        public override void Spawned()
        {
            base.Spawned();

            if (Object.HasStateAuthority)
                PlayerCount = 0;
        }


        // Клієнт викликає через RPC
        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPC_SetReady(PlayerRef player, NetworkBool isReady)
        {
            int index = player.PlayerId - 1;

            if (index < 0 || index >= ReadyStates.Length)
                return;

            ReadyStates.Set(index, isReady);
            Debug.Log($"[ReadyManager] Player {player} ready: {isReady}");
            CheckAllReady();
        }


        // Хост викликає коли гравець виходить
        public void RemovePlayer(PlayerRef player)
        {
            int index = player.PlayerId - 1;

            if (index >= 0 && index < ReadyStates.Length)
                ReadyStates.Set(index, false);
        }


        public void ResetReadyState()
        {
            for (int i = 0; i < ReadyStates.Length; i++)
                ReadyStates.Set(i, false);
        }


        // Перевірка тільки на хості (StateAuthority)
        private void CheckAllReady()
        {
            if (!Object.HasStateAuthority)
                return;

            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                int index = player.PlayerId - 1;

                if (index < 0 || index >= ReadyStates.Length || !ReadyStates.Get(index))
                    return;
            }

            OnAllPlayersReady?.Invoke();
        }


        // Повернути стан готовності для конкретного гравця (для UI)
        public bool IsReady(PlayerRef player)
        {
            int index = player.PlayerId - 1;

            if (index < 0 || index >= ReadyStates.Length)
                return false;

            return ReadyStates.Get(index);
        }
    }
}
