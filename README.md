# VFX Preset Manager

Десктоп-приложение и локальный REST API для учёта, организации, генерации 512×512 PNG-масок и оценки производительности спецэффектов (VFX) для проектов на **Unity (URP / HDRP)** и **Unreal Engine 5 (Niagara)** под целевые платформы **Телефон (Mobile / AR)**, **Игры (PC / Консоли)** и **Шлем (VR)**.

**Исполнитель:** Стативкина Светлана Федоровна  
**Учебное заведение:** ГАПОУ «Оренбургский колледж экономики и информатики» (ОКЭИ), специальность 09.02.07, МДК 01.01

## Архитектура и стек
- `VfxManager.Core` — модели предметной области, интерфейсы (SOLID), валидатор, расчёт бюджета производительности, парсер Unity `.prefab` (YAML) и генератор кода Unity C# / UE5 HLSL, паттерны **Фасад** (`VfxCatalogFacade`) и **Хранитель** (`CatalogMemento`, `CatalogHistory`).
- `VfxManager.Api` — ASP.NET Core MVC REST API (`PresetsController`), Entity Framework Core + SQLite, Serilog, Swagger UI, глобальная обработка исключений.
- `VfxManager.Wpf` — десктоп-интерфейс (WPF, XAML, MVVM), Dependency Injection, Serilog, генератор 512×512 RGBA PNG-масок, медиа-превью (`.mp4` / `.png`), Drag & Drop, автосканирование папок проектов, 1-клик экспорт пакетов в Unity/UE5, автовосстановление состояния (`app_state.json`).
- `VfxManager.Tests` — модульные тесты xUnit (7/7).

## Запуск из исходников (Visual Studio Community / .NET 10)
1. Откройте `VfxPresetManager.sln` в Visual Studio Community (или выполните `dotnet build`).
2. Назначьте проект `VfxManager.Wpf` запускаемым и нажмите `F5`.
3. Локальный API (`http://localhost:5178`) и база SQLite запустятся автоматически; документация API доступна по адресу `http://localhost:5178/swagger`.

## Запуск модульных тестов
```bash
dotnet test VfxManager.Tests/VfxManager.Tests.csproj
```
