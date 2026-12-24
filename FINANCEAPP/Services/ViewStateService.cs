using System.Collections.Concurrent;

namespace FINANCEAPP.Services
{
    /// <summary>Diccionario en memoria por clave de pantalla (SPEC-27-01, RF-21). Se registra como Singleton.</summary>
    public class ViewStateService : IViewStateService
    {
        private readonly ConcurrentDictionary<string, object> _states = new(StringComparer.Ordinal);

        public T? Get<T>(string key) where T : class =>
            _states.TryGetValue(key, out var state) ? state as T : null;

        public void Set<T>(string key, T state) where T : class => _states[key] = state;
    }
}
