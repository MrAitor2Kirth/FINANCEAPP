using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using FINANCEAPP.Services;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Valor de una lista de seguimiento (SPEC-01-13): un símbolo de Yahoo con su nombre a mostrar, un precio objetivo
    /// opcional y la última cotización descargada (guardada para verla sin conexión). Precios en decimal(18,4):
    /// excepción a la convención de importes, porque divisas e índices necesitan más de 2 decimales.
    /// </summary>
    public class WatchlistItem : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        /// <summary>Identificador único del valor</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Lista a la que pertenece (Watchlist.Id). Sin clave foránea: el servicio borra los valores con la lista.</summary>
        public int WatchlistId { get; set; }

        /// <summary>Símbolo de Yahoo escrito por el usuario, en mayúsculas y sin espacios (p. ej. ACS.MC, ^IBEX, EURUSD=X)</summary>
        [Required(ErrorMessage = "El símbolo es obligatorio")]
        [StringLength(20, ErrorMessage = "El símbolo no puede superar los 20 caracteres")]
        public string Symbol { get; set; } = string.Empty;

        /// <summary>Nombre a mostrar; vacío = nombre automático (empresa, catálogo, índice o el propio símbolo)</summary>
        [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres")]
        public string? DisplayName { get; set; }

        /// <summary>Orden del valor dentro de la lista</summary>
        public int SortOrder { get; set; }

        /// <summary>Precio objetivo opcional (mayor que 0)</summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal? TargetPrice { get; set; }

        /// <summary>Dirección del objetivo: "Encima" o "Debajo" (WatchlistRules); vacía si no hay objetivo</summary>
        [StringLength(10)]
        public string? TargetDirection { get; set; }

        /// <summary>Símbolo que devolvió Yahoo (p. ej. ACS.MC al escribir ACS); evita volver a probar sufijos</summary>
        [StringLength(20)]
        public string? ResolvedSymbol { get; set; }

        /// <summary>Último precio descargado</summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal? LastPrice { get; set; }

        /// <summary>Cierre de la sesión anterior a ese precio</summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal? PreviousClose { get; set; }

        /// <summary>Divisa de la cotización según Yahoo, tal cual (p. ej. EUR, USD, GBp); vacía si Yahoo no la da</summary>
        [StringLength(10)]
        public string? QuoteCurrency { get; set; }

        /// <summary>Hora del precio según Yahoo</summary>
        public DateTime? PriceTime { get; set; }

        /// <summary>Hora del último intento de descarga (para no repetirla antes de 1 minuto al volver a Inicio)</summary>
        public DateTime? LastAttemptAt { get; set; }

        /// <summary>Error del último intento; vacío si fue bien</summary>
        [StringLength(200)]
        public string? LastError { get; set; }

        /// <summary>Fecha de creación</summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>Fecha de la última modificación</summary>
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        /// <summary>Nombre a mostrar ya resuelto por el servicio. No se mapea a la base de datos.</summary>
        [NotMapped]
        public string ResolvedName { get; set; } = string.Empty;

        /// <summary>Id de la empresa de /companies con el mismo ticker (botón «Ver gráfico»); lo rellena el servicio. No se mapea.</summary>
        [NotMapped]
        public int? OwnCompanyId { get; set; }

        /// <summary>Variación del día en % frente al cierre anterior; null sin precio o sin cierre anterior</summary>
        [NotMapped]
        public decimal? ChangePercent => WatchlistRules.ChangePercent(LastPrice, PreviousClose);

        /// <summary>Distancia al objetivo en % = (objetivo − precio) ÷ precio × 100; null sin objetivo o sin precio</summary>
        [NotMapped]
        public decimal? TargetDistancePercent => WatchlistRules.TargetDistancePercent(LastPrice, TargetPrice);

        /// <summary>Si el precio ha alcanzado el objetivo en su dirección</summary>
        [NotMapped]
        public bool IsTargetReached => WatchlistRules.IsTargetReached(LastPrice, TargetPrice, TargetDirection);
    }
}
