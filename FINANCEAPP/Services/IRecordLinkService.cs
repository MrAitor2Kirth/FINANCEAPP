namespace FINANCEAPP.Services
{
    /// <summary>Tablas con filas que pueden haber quedado sin padre (SPEC-19-01)</summary>
    public enum RecordLinkKind
    {
        SafeHavenOperation,
        PropertyOperation,
        FundOperation,
        FundValueHistory,
        BankOperation,
        CompanyOperation
    }

    /// <summary>Fila cuyo padre no se encontró al pasar a enlaces por Id</summary>
    public class OrphanRecord
    {
        public RecordLinkKind Kind { get; init; }
        public int Id { get; init; }

        /// <summary>Qué es la fila, para mostrarla</summary>
        public string KindLabel { get; init; } = string.Empty;

        public DateTime Date { get; init; }
        public decimal Amount { get; init; }
        public string Type { get; init; } = string.Empty;

        /// <summary>Nombre del padre que guardaba la fila</summary>
        public string StoredName { get; init; } = string.Empty;

        /// <summary>Cuánto cambiará el saldo de la cuenta al reasignarla; vacío si no afecta a un saldo (RF-7)</summary>
        public decimal? BalanceEffect { get; init; }
    }

    /// <summary>Un posible padre para reasignar una fila</summary>
    public record RecordLinkParent(int Id, string Name);

    /// <summary>
    /// Registros sin enlazar (SPEC-19-01, RF-7): filas que no encontraron a su padre y que el usuario reasigna a mano.
    /// </summary>
    public interface IRecordLinkService
    {
        /// <summary>Filas sin padre, de todos los módulos ya migrados</summary>
        Task<List<OrphanRecord>> GetOrphansAsync();

        /// <summary>Posibles padres de un tipo de fila, por nombre</summary>
        Task<List<RecordLinkParent>> GetParentsAsync(RecordLinkKind kind);

        /// <summary>Enlaza la fila con su padre y recalcula los totales de este en una transacción. Devuelve el error, o null si fue bien.</summary>
        Task<string?> AssignAsync(RecordLinkKind kind, int recordId, int parentId);

        /// <summary>
        /// Elimina una fila sin enlazar, que no cuenta en ningún total. Rechaza la que ya tiene padre o está ligada a una venta,
        /// un lote, un traspaso o un dividendo. Devuelve el error, o null si fue bien.
        /// </summary>
        Task<string?> DeleteAsync(RecordLinkKind kind, int recordId);
    }
}
