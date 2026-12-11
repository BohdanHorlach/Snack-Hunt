using Fusion;
using UnityEngine;


namespace Assets.Scripts.Network
{
    [System.Serializable]
    public struct PlayerSpawnConfig
    {
        [System.Serializable]
        public struct SpawnConfig
        {
            public NetworkPrefabRef Prefab;
            public Transform Position;
        }

        public SpawnConfig[] Configs;
    }
}