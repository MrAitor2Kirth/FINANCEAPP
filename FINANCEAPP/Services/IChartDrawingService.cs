using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Líneas que el usuario dibuja sobre el gráfico de cotización de una empresa (SPEC-05-03, RF-14 a RF-20).
    /// </summary>
    public interface IChartDrawingService
    {
        /// <summary>Dibujos de la empresa, del más antiguo al más reciente. Sin seguimiento.</summary>
        Task<List<ChartDrawing>> GetForCompanyAsync(int companyId);

        /// <summary>Crea un dibujo en la empresa. Devuelve el dibujo guardado (copia, sin seguimiento).</summary>
        Task<ChartDrawingResult> CreateAsync(int companyId, ChartDrawingInput input);

        /// <summary>Cambia puntos, color, grosor o prolongación de un dibujo (el tipo y la empresa no cambian).</summary>
        Task<ChartDrawingResult> UpdateAsync(int drawingId, ChartDrawingInput input);

        /// <summary>Borra un dibujo.</summary>
        Task<ChartDrawingResult> DeleteAsync(int drawingId);

        /// <summary>
        /// Vuelve a guardar un dibujo borrado con su mismo Id y SystemId (deshacer un borrado o rehacer un alta, RF-20).
        /// </summary>
        Task<ChartDrawingResult> RestoreAsync(ChartDrawing snapshot);

        /// <summary>
        /// Lleva un dibujo del estado <paramref name="from"/> al <paramref name="to"/> (RF-20): sin origen lo restaura, sin
        /// destino lo borra y con los dos lo actualiza. Es la operación común de deshacer y rehacer.
        /// </summary>
        Task<ChartDrawingResult> ApplyAsync(ChartDrawing? from, ChartDrawing? to);

        /// <summary>
        /// Borra todos los dibujos de la empresa en un único guardado (papelera, RF-22) y devuelve las copias borradas para
        /// poder deshacerlo.
        /// </summary>
        Task<ChartDrawingBatchResult> DeleteAllAsync(int companyId);

        /// <summary>
        /// Vuelve a guardar varios dibujos borrados con su mismo Id y SystemId en un único guardado (deshacer la papelera).
        /// Falla entero, sin guardar ninguno, si alguno ya existe o si la empresa superaría el máximo.
        /// </summary>
        Task<ChartDrawingBatchResult> RestoreManyAsync(IReadOnlyList<ChartDrawing> snapshots);

        /// <summary>Borra varios dibujos por Id en un único guardado (rehacer la papelera).</summary>
        Task<ChartDrawingBatchResult> DeleteManyAsync(IReadOnlyList<int> drawingIds);
    }

    /// <summary>
    /// Reglas fijas de los dibujos (RF-19): tipos, paleta, grosor y límite por empresa
    /// </summary>
    public static class ChartDrawingRules
    {
        public const string Horizontal = "Horizontal";
        public const string Vertical = "Vertical";
        public const string Trend = "Trend";

        /// <summary>Rango (RF-25): rectángulo con dos fechas y dos precios</summary>
        public const string Range = "Range";

        /// <summary>Máximo de dibujos por empresa</summary>
        public const int MaxPerCompany = 200;

        public const int MinWidth = 1;
        public const int MaxWidth = 3;

        /// <summary>Color por defecto de los dibujos nuevos (el primero de la paleta)</summary>
        public const string DefaultColor = "#F97316";

        /// <summary>Paleta de 6 colores para los dibujos</summary>
        public static readonly string[] Palette =
        {
            "#F97316", // naranja
            "#2563EB", // azul
            "#0D9488", // verde azulado
            "#DB2777", // rosa
            "#111827", // casi negro
            "#7C3AED"  // violeta
        };

        public static bool IsKind(string? kind) => kind == Horizontal || kind == Vertical || kind == Trend || kind == Range;

        /// <summary>Tipos con dos puntos (fecha y precio en cada uno): tendencia y rango</summary>
        public static bool HasTwoPoints(string? kind) => kind == Trend || kind == Range;

        public static bool IsPaletteColor(string? color) =>
            color != null && Palette.Any(c => string.Equals(c, color, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Datos de un dibujo para crearlo o cambiarlo (copia: el modal no enlaza la entidad del contexto)
    /// </summary>
    public class ChartDrawingInput
    {
        /// <summary>"Horizontal", "Vertical" o "Trend"</summary>
        public string Kind { get; set; } = string.Empty;

        public DateTime? Date1 { get; set; }
        public decimal? Price1 { get; set; }
        public DateTime? Date2 { get; set; }
        public decimal? Price2 { get; set; }

        /// <summary>Solo la tendencia</summary>
        public bool ExtendRight { get; set; }

        /// <summary>Rango (RF-26): distancia de la paralela (precio en horizontal y tendencia, días en vertical); vacía = línea sola</summary>
        public decimal? ChannelOffset { get; set; }

        public string Color { get; set; } = ChartDrawingRules.DefaultColor;
        public int Width { get; set; } = 2;
    }

    /// <summary>
    /// Resultado de una operación sobre los dibujos
    /// </summary>
    public class ChartDrawingResult
    {
        /// <summary>true si se guardó</summary>
        public bool Success { get; set; }

        /// <summary>Mensaje de error en español si no se guardó</summary>
        public string? ErrorMessage { get; set; }

        /// <summary>Dibujo guardado (copia sin seguimiento); vacío tras borrar</summary>
        public ChartDrawing? Drawing { get; set; }

        public static ChartDrawingResult Fail(string message) => new() { Success = false, ErrorMessage = message };

        public static ChartDrawingResult Ok(ChartDrawing? drawing = null) => new() { Success = true, Drawing = drawing };
    }

    /// <summary>
    /// Dibujo copiado (RF-17): lo que hace falta para pegarlo en otro sitio, otra empresa o otra temporalidad
    /// </summary>
    public class ChartDrawingClip
    {
        public string Kind { get; set; } = string.Empty;
        public string Color { get; set; } = ChartDrawingRules.DefaultColor;
        public int Width { get; set; } = 2;
        public bool ExtendRight { get; set; }

        /// <summary>Rango (RF-26): distancia de la paralela, que se pega igual</summary>
        public decimal? ChannelOffset { get; set; }

        /// <summary>Tendencia: días naturales entre sus dos puntos</summary>
        public int DurationDays { get; set; }

        /// <summary>
        /// Tendencia: diferencia de precio entre los dos puntos (precio 2 − precio 1), en valor absoluto con su signo.
        /// Con la misma duración conserva la forma de la línea en el gráfico (cambio 15/11/2026: antes era una variación en %,
        /// que aplanaba la línea al pegarla a un precio más bajo)
        /// </summary>
        public decimal PriceDelta { get; set; }
    }

    /// <summary>
    /// Un paso del historial de deshacer y rehacer (RF-20): el dibujo antes y después. Sin «antes» fue un alta; sin
    /// «después», un borrado.
    /// </summary>
    public class ChartDrawingChange
    {
        public ChartDrawing? Before { get; set; }
        public ChartDrawing? After { get; set; }

        /// <summary>
        /// Borrado de varios dibujos a la vez (papelera, RF-22): los dibujos borrados, que se deshacen y rehacen como un
        /// solo paso. Si tiene valor, Before y After van vacíos.
        /// </summary>
        public List<ChartDrawing>? DeletedGroup { get; set; }
    }

    /// <summary>
    /// Resultado de una operación sobre varios dibujos (papelera y su deshacer)
    /// </summary>
    public class ChartDrawingBatchResult
    {
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }

        /// <summary>Dibujos afectados (copias sin seguimiento)</summary>
        public List<ChartDrawing> Drawings { get; set; } = new();

        public static ChartDrawingBatchResult Fail(string message) => new() { Success = false, ErrorMessage = message };

        public static ChartDrawingBatchResult Ok(List<ChartDrawing> drawings) => new() { Success = true, Drawings = drawings };
    }
}
