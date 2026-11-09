namespace FINANCEAPP.Models
{
    /// <summary>
    /// Registro con un identificador global, único e inmutable (SPEC-19-01), como el SystemId de Business Central.
    /// Lo asigna AppDbContext al dar de alta; es interno: ni se muestra ni se exporta.
    /// </summary>
    public interface ISystemIdentified
    {
        Guid SystemId { get; set; }
    }
}
