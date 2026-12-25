using VContainer;
using VContainer.Unity;

namespace Assets.Scripts.General.DI
{
    public class TitleLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            // Своїх сервісів у меню поки немає.
            // Скоуп потрібен, щоб заінжектити об'єкти зі списку Auto Inject.
        }
    }
}
