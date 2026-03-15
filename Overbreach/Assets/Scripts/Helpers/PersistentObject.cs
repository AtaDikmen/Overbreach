using UnityEngine;

namespace Helpers
{
    public class PersistentObject : MonoBehaviour
    {
        private void Awake()
        {
            var objs = FindObjectsByType<PersistentObject>(FindObjectsSortMode.None);

            foreach(var obj in objs)
            {
                // Eğer benden başka (obj != this) ve benimle aynı isimde biri varsa, ben sonradan gelmiş bir kopyayım, kendimi sil.
                if(obj != this && obj.gameObject.name == gameObject.name)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            transform.SetParent(null);

            DontDestroyOnLoad(gameObject);
        }
    }
}
