namespace FINANCEAPP.Services
{
    /// <summary>
    /// Puerta compartida (Scoped, una por ventana) para los bloques de Inicio que leen y guardan después de cargar la
    /// página: listas de seguimiento (SPEC-01-13) y política monetaria (SPEC-24-01). Comparten el DbContext, que no
    /// admite dos operaciones a la vez: cada acceso a la BD pasa por aquí y las descargas van fuera.
    /// No es reentrante: dentro de <see cref="RunAsync"/> no se vuelve a llamar a la puerta.
    /// </summary>
    public sealed class DbAccessGate : IDisposable
    {
        private readonly SemaphoreSlim _semaphore = new(1, 1);

        /// <summary>Ejecuta un acceso a la BD en exclusiva</summary>
        public async Task<T> RunAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
        {
            await _semaphore.WaitAsync(cancellationToken);
            try
            {
                return await action();
            }
            finally
            {
                _semaphore.Release();
            }
        }

        /// <summary>Ejecuta un acceso a la BD en exclusiva</summary>
        public async Task RunAsync(Func<Task> action, CancellationToken cancellationToken = default)
        {
            await _semaphore.WaitAsync(cancellationToken);
            try
            {
                await action();
            }
            finally
            {
                _semaphore.Release();
            }
        }

        /// <summary>
        /// Reserva la puerta hasta liberar el resultado (p. ej. mientras el gráfico de cotización, que usa el mismo
        /// contexto, está abierto en Inicio)
        /// </summary>
        public async Task<IDisposable> HoldAsync(CancellationToken cancellationToken = default)
        {
            await _semaphore.WaitAsync(cancellationToken);
            return new Lease(_semaphore);
        }

        public void Dispose() => _semaphore.Dispose();

        private sealed class Lease : IDisposable
        {
            private SemaphoreSlim? _semaphore;

            public Lease(SemaphoreSlim semaphore) => _semaphore = semaphore;

            public void Dispose()
            {
                // Liberar dos veces no debe soltar la puerta de otro
                var semaphore = Interlocked.Exchange(ref _semaphore, null);
                try
                {
                    semaphore?.Release();
                }
                catch (ObjectDisposedException)
                {
                    // La ventana ya se cerró
                }
            }
        }
    }
}
