namespace FINANCEAPP.Services
{
    /// <summary>
    /// Noticias financieras (SPEC-26-01): descarga de los canales del catálogo y de las empresas, agrupación sin
    /// duplicados, clasificación, relevancia y consultas. La descarga va fuera de la BD y cada acceso a la BD pasa por
    /// <see cref="DbAccessGate"/> (Inicio comparte el contexto). No es reentrante.
    /// </summary>
    public interface INewsService
    {
        /// <summary>Última descarga, ajuste de la IA y si hay clave de Claude</summary>
        Task<NewsStatus> GetStatusAsync();

        /// <summary>true si la última descarga general tiene más de 2 horas (RF-3)</summary>
        Task<bool> IsRefreshDueAsync();

        /// <summary>
        /// Descarga general: canales del catálogo y empresas con inversión abierta (RF-3). Sin <paramref name="force"/>,
        /// no hace nada si no toca. Un canal que falla no detiene el resto.
        /// </summary>
        Task<NewsRefreshSummary> RefreshAsync(bool force, IProgress<NewsRefreshProgress>? progress = null, CancellationToken cancellationToken = default);

        /// <summary>Descarga las noticias de una empresa o un valor de seguimiento si no se hizo en la última hora (RF-7)</summary>
        Task<NewsRefreshSummary> RefreshCompanyAsync(int? companyId, string? symbol, CancellationToken cancellationToken = default);

        /// <summary>
        /// Las historias de un día en tres bloques (RF-5, cambio del 10/12/2026): tus empresas y seguimiento, las 3 empresas
        /// del catálogo que más ruido hacen fuera de tu cartera y Mercado (10), más los nombres que se repiten (RF-12)
        /// </summary>
        Task<NewsDayView> GetDayAsync(DateTime day, bool orderByAi);

        /// <summary>Historias que cumplen un filtro (RF-6), por fecha y relevancia (máximo 300)</summary>
        Task<List<NewsStoryView>> SearchAsync(NewsFilter filter);

        /// <summary>Las historias más relevantes del último día con noticias, para Inicio (RF-10). No descarga nada.</summary>
        Task<NewsHomeView> GetHomeAsync();

        /// <summary>Empresas y valores de seguimiento para los filtros</summary>
        Task<List<NewsCompanyOption>> GetCompanyOptionsAsync();

        /// <summary>Historias del día que se enviarían a la IA y tokens estimados (RF-9), sin enviar nada</summary>
        Task<NewsAiEstimate> EstimateAiAsync(DateTime day);

        /// <summary>Envía a la IA los titulares y medios de las historias del día y guarda su puntuación (RF-9)</summary>
        Task<AppSettingResult> ScoreDayWithAiAsync(DateTime day, CancellationToken cancellationToken = default);

        /// <summary>Activa o desactiva la puntuación con IA (clave News.AiEnabled)</summary>
        Task<AppSettingResult> SaveAiEnabledAsync(bool enabled);
    }

    public class NewsStatus
    {
        public DateTime? LastUpdate { get; set; }
        public bool AiEnabled { get; set; }
        public bool HasAiKey { get; set; }
        public int StoryCount { get; set; }

        /// <summary>El botón «Puntuar con IA» se ve</summary>
        public bool CanUseAi => AiEnabled && HasAiKey;
    }

    public class NewsRefreshProgress
    {
        public int Done { get; set; }
        public int Total { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class NewsRefreshSummary
    {
        public bool Skipped { get; set; }
        public bool Cancelled { get; set; }
        public int Channels { get; set; }
        public int NewArticles { get; set; }
        public int NewStories { get; set; }
        public List<string> Errors { get; } = new();
    }

    public class NewsFilter
    {
        public string? EntityKey { get; set; }
        public NewsEntityKind? EntityKind { get; set; }
        public int? CompanyId { get; set; }
        public string? Symbol { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }

        public bool IsEmpty => EntityKey == null && EntityKind == null && CompanyId == null && Symbol == null && From == null && To == null;
    }

    public class NewsArticleView
    {
        public string Publisher { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Summary { get; set; }
        public string Url { get; set; } = string.Empty;
        public DateTime PublishedAt { get; set; }
        public bool DateEstimated { get; set; }
    }

    public class NewsStoryView
    {
        public int Id { get; set; }
        public DateTime StoryDate { get; set; }
        public DateTime FirstPublishedAt { get; set; }
        public string Title { get; set; } = string.Empty;

        /// <summary>Enlace de la noticia del medio de más peso</summary>
        public string Url { get; set; } = string.Empty;

        /// <summary>Resumen del artículo principal si no repite el titular (para el tooltip de traducción, RF-13)</summary>
        public string? Summary { get; set; }

        public List<string> Publishers { get; set; } = new();
        public List<string> Entities { get; set; } = new();
        public List<string> Companies { get; set; } = new();

        /// <summary>Empresas del catálogo que no tienes ni sigues</summary>
        public List<string> OtherCompanies { get; set; } = new();

        /// <summary>Tiene alguna de tus empresas o valores de seguimiento</summary>
        public bool IsMine { get; set; }

        /// <summary>Tickers del catálogo de sus empresas «fuera de tu cartera» (para agrupar el ruido)</summary>
        public List<string> CatalogSymbols { get; set; } = new();

        /// <summary>Familias de medios distintos (para el ruido)</summary>
        public List<string> MediaFamilies { get; set; } = new();

        /// <summary>Claves de las gestoras de la historia (para el ruido)</summary>
        public List<string> AssetManagerKeys { get; set; } = new();

        public decimal Relevance { get; set; }
        public List<NewsScorePart> Breakdown { get; set; } = new();
        public int? AiScore { get; set; }
        public string? AiSummary { get; set; }
        public bool AiStale { get; set; }
        public List<NewsArticleView> Articles { get; set; } = new();
    }

    public class NewsDayView
    {
        /// <summary>Historias con tus empresas o valores de seguimiento, por puntuación</summary>
        public List<NewsStoryView> Mine { get; set; } = new();

        /// <summary>Las 3 empresas del catálogo que más ruido hacen fuera de tu cartera</summary>
        public List<NewsOutsideView> Outside { get; set; } = new();

        /// <summary>Las 10 historias sin tus empresas de más puntuación</summary>
        public List<NewsStoryView> Market { get; set; } = new();

        /// <summary>Nombres que se repiten en 4 medios o más y no son empresas conocidas</summary>
        public List<NewsRepeatedName> RepeatedNames { get; set; } = new();

        public int TotalStories { get; set; }
        public bool IsEmpty => TotalStories == 0;
    }

    public class NewsOutsideView
    {
        public string Symbol { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;

        /// <summary>Ruido del día: medios distintos + gestoras que hablan de ella</summary>
        public int Noise { get; set; }

        /// <summary>Ruido medio de los 7 días anteriores</summary>
        public decimal UsualNoise { get; set; }

        public int Stories { get; set; }
        public NewsStoryView Best { get; set; } = new();
    }

    public class NewsHomeView
    {
        /// <summary>Día de las historias; vacío si no hay ninguna</summary>
        public DateTime? Day { get; set; }

        public List<NewsStoryView> Stories { get; set; } = new();
    }

    public class NewsCompanyOption
    {
        public int? CompanyId { get; set; }
        public string? Symbol { get; set; }
        public string Name { get; set; } = string.Empty;

        /// <summary>Valor del desplegable: «c:{Id}» o «s:{SÍMBOLO}»</summary>
        public string Value => CompanyId.HasValue ? $"c:{CompanyId}" : $"s:{Symbol}";
    }

    public class NewsAiEstimate
    {
        public int Stories { get; set; }
        public int EstimatedTokens { get; set; }
    }
}
