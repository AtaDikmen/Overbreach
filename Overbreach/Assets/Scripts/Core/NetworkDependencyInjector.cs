using UnityEngine;
using VContainer.Unity;

namespace Core
{
    // Bu script, Normcore tarafından oluşturulan karakterlerin VContainer aracılığıyla bağımlılıklarını çözmek için kullanılır.
    [DefaultExecutionOrder(-100)]
    public class NetworkDependencyInjector : MonoBehaviour
    {
        private void Awake()
        {
            var scope = LifetimeScope.Find<GameLifetimeScope>();
            if (scope != null)
                scope.Container.InjectGameObject(gameObject);
            else
                Debug.LogError("[NetworkDependencyInjector] Scope bulunamadı! Karakter servisleri alamayacak.");
        }
    }
}
