namespace FINANCEAPP.Models
{
    /// <summary>
    /// Entidad que se puede dar de alta desde un Excel de importación (SPEC-20-04). Campo interno: no se muestra ni se exporta.
    /// </summary>
    public interface IImportTracked
    {
        /// <summary>Fecha y hora de la importación; vacía = alta manual</summary>
        DateTime? ImportedAt { get; set; }
    }
}
