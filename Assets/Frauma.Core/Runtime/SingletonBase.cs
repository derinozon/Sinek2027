using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Frauma.Core {
    public abstract partial class SingletonBase<T> : MonoBehaviour where T : SingletonBase<T> {
        // Holds a destroyed MonoBehaviour across play sessions when domain reload is off.
        [AutoStaticsCleanup]
        private static T instance;

        public static T Instance {
            get {
                if (instance == null) {
                    Debug.LogWarning("Singleton is null!");
                }
                return instance;
            }
        }

        protected void SetupSingleton() {
            if (instance == null) {
                instance = (T)this;
            }
            else {
                Destroy(gameObject);
            }
        }
    }
}