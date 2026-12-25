using Assets.Scripts.Network;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Assets.Scripts.General.DI
{
    public class ProjectLifetimeScope : LifetimeScope
    {
        [SerializeField] private NetworkBootstrap _bootstrap;
        [SerializeField] private PlayerSpawner _spawner;

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterComponent(_bootstrap);
            builder.RegisterComponent(_spawner);
        }
    }
}
