namespace VfxManager.Wpf.Services;

/// <summary>
/// Метаданные курсового проекта, отображаемые в окне «О курсовом проекте».
/// </summary>
public static class AppMetadata
{
    /// <summary>Название приложения.</summary>
    public const string AppTitle = "VFX PRESET MANAGER";

    /// <summary>Официальная тема курсового проекта.</summary>
    public const string ProjectTopic = "Разработка десктоп-приложения и API для учёта и оценки пресетов спецэффектов (VFX) для мобильных, игровых и VR/AR-проектов";

    /// <summary>ФИО исполнителя.</summary>
    public const string AuthorName = "Стативкина Светлана Федоровна";

    /// <summary>Учебное заведение и специальность.</summary>
    public const string Institution = "ГАПОУ «Оренбургский колледж экономики и информатики» (ОКЭИ), 09.02.07";

    /// <summary>Адрес локального REST API.</summary>
    public const string ApiBaseUrl = "http://localhost:5178";

    /// <summary>Адрес документации Swagger UI.</summary>
    public const string SwaggerUrl = "http://localhost:5178/swagger";
}
