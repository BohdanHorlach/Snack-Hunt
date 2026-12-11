using Fusion;
using System;
using System.Collections.Generic;
using UnityEngine;


namespace Assets.Scripts.Network
{
    public class PlayerSpawner : MonoBehaviour
    {
        [SerializeField] private PlayerSpawnConfig _spawnConfig;

        private readonly List<PlayerRef> _joinOrder = new();
        private readonly Dictionary<PlayerRef, NetworkObject> _spawned = new();

        public static PlayerSpawner Instance;


        private void Awake()
        {
            if (Instance == null)
                Instance = this;
        }


        private (NetworkPrefabRef, Transform) GetPrefabData(PlayerRef player)
        {
            _joinOrder.Add(player);
            int index = _joinOrder.Count - 1;

            if (index >= _spawnConfig.Configs.Length)
                throw new Exception("Too many players connected");

            NetworkPrefabRef prefab = _spawnConfig.Configs[index].Prefab;
            Transform spawnPoint = _spawnConfig.Configs[index].Position;

            return (prefab, spawnPoint);
        }


        public NetworkObject Spawn(NetworkRunner runner, PlayerRef player)
        {
            if (!runner.IsServer)
                return null;

            (NetworkPrefabRef prefab, Transform spawnPoint) = GetPrefabData(player);

            NetworkObject networkPlayerObject = runner.Spawn(
                prefab,
                spawnPoint.position,
                Quaternion.identity,
                player
            );

            _spawned[player] = networkPlayerObject;
            runner.SetPlayerObject(player, networkPlayerObject);

            Debug.Log($"<color=green>[PlayerSpawner]</color> Spawned player {player}");
            return networkPlayerObject;
        }


        public void Despawn(NetworkRunner runner, PlayerRef player)
        {
            if (!runner.IsServer)
                return;

            _joinOrder.Remove(player);

            if (!_spawned.TryGetValue(player, out NetworkObject networkObject))
                return;

            runner.Despawn(networkObject);
            _spawned.Remove(player);

            Debug.Log($"<color=red>[PlayerSpawner]</color> Despawned player {player}");
        }
    }
}
