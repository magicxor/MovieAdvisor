# MovieAdvisor

Утилита для запуска раз в сутки (cron / Task Scheduler): забирает каталог фильмов из
неофициального API Cineplex, находит новинки, вышедшие в прокат, прогоняет их через
фильтр и шлёт уведомление. Сейчас уведомление — просто вывод в stdout.

## Архитектура

Все компоненты — за интерфейсами и собираются через DI в `Program.cs`:

| Интерфейс | Текущая реализация | Назначение |
|---|---|---|
| `IMovieProvider` | `CineplexMovieProvider` | Достаёт каталог фильмов (все поля API + `ExtraFields` для новых полей) |
| `ICineplexApiKeyProvider` | `CineplexApiKeyProvider` | Достаёт/кэширует `Ocp-Apim-Subscription-Key`, при 401 сам обновляет его из бандла сайта |
| `IMovieFilter` | `ConfigurableMovieFilter` | `IsWorthWatching(Movie)` — решает, стоит ли уведомлять |
| `INotificationService` | `ConsoleNotificationService` | Доставка уведомлений (stdout) |
| `ISeenMoviesStore` | `JsonFileSeenMoviesStore` | Состояние между запусками (JSON-файл) |

Оркестратор `MovieCheckRunner` за один запуск: каталог → фильтр «в прокате»
(`IsNowPlaying && HasShowtimes`) → дифф с состоянием → `IsWorthWatching` → уведомление →
сохранение состояния. Отфильтрованные фильмы тоже записываются в состояние, чтобы не
переоценивать их каждый день.

Логи идут в **stderr**, уведомления — в **stdout**: в кроне stdout можно перенаправлять
прямо в канал доставки. Ненулевой exit code при ошибке — чтобы планировщик заметил сбой.

## Конфигурация (`appsettings.json`)

- `Cineplex` — базовый URL, ключ, язык, размер страницы.
- `Filter` — `ExcludedLanguages`, `ExcludedGenres`, `ExcludedNameSubstrings`, `ExcludeEvents` (см. пример в файле).
- `State:FilePath` — путь к JSON-состоянию. Относительный путь резолвится от папки
  приложения (не от CWD), чтобы крон работал без `cd`.
- `Runner:NotifyOnFirstRun` — по умолчанию `false`: первый запуск только засеивает
  состояние (иначе прилетело бы ~50 уведомлений разом).
- `Runner:RetentionDays` — чистка записей старше N дней.

Любой параметр можно переопределить переменной окружения: `Cineplex__SubscriptionKey=...`,
`State__FilePath=/data/seen-movies.json` и т.д.

## Запуск

```bash
dotnet publish MovieAdvisor -c Release -o out
./out/MovieAdvisor            # или dotnet out/MovieAdvisor.dll
```

Cron (уведомления в лог-файл):

```
0 9 * * *  /opt/movieadvisor/MovieAdvisor >> /var/log/movieadvisor/new-movies.log 2>> /var/log/movieadvisor/errors.log
```

Windows Task Scheduler:

```
schtasks /Create /TN MovieAdvisor /SC DAILY /ST 09:00 /TR "C:\tools\MovieAdvisor\MovieAdvisor.exe"
```

Docker (состояние — на volume, иначе каждый запуск будет «первым»):

```bash
docker build -t movieadvisor -f MovieAdvisor/Dockerfile .
docker run --rm -v movieadvisor-state:/data -e State__FilePath=/data/seen-movies.json movieadvisor
```

## Про API Cineplex и авто-обновление ключа

API неофициальный. `Ocp-Apim-Subscription-Key` — публичный ключ, зашитый в JS-бандл
cineplex.com. Он **ротируется** (проверено: за сутки ключ в бандле сменился), поэтому
утилита обновляет его сама и хардкод в конфиге трогать обычно не нужно.

Как это работает (`CineplexApiKeyProvider`):

1. Берётся ключ из кэша (`cineplex-key.json`), а если кэша нет — из `Cineplex:SubscriptionKey`.
2. Если API отвечает **401/403**, `CineplexMovieProvider` дергает `RefreshKeyAsync`:
   скачивает главную, находит первичные Next.js-чанки и достаёт из них ключ.
3. Свежий ключ кэшируется в `cineplex-key.json` — следующие запуски скрапинг не делают.

Важная тонкость: в бандле лежит **несколько** ключей (по одному на разные бэкенды
Cineplex). Скрапер выбирает не первый попавшийся, а тот, что расположен ближе всего в
исходнике к URL нужного API (`.../theatrical/...`) — иначе легко схватить чужой ключ,
который для этого эндпоинта может и не подойти.

Скрапинг — это **fallback**, а не основной путь: пока текущий ключ валиден, сеть трогается
только ради самого API. Скрапер сломается, только если Cineplex радикально поменяет
структуру бандла — тогда в лог упадёт внятная ошибка, и достаточно будет поправить
регэксп/эвристику в `CineplexApiKeyProvider` (или временно вписать рабочий ключ в конфиг).

## Планы расширения

- **Telegram/email**: новая реализация `INotificationService`, замена одной строки в DI.
- **IMDB / Rotten Tomatoes**: отдельный `IMovieEnricher` (или декоратор над
  `IMovieProvider`), обогащающий `Movie` рейтингами; фильтр расширяется полями типа
  `ImdbRating < 7.0m`. Все поля Cineplex уже прокидываются как есть, неизвестные —
  в `Movie.ExtraFields`.
- **Фильтр по кинотеатру**: у Cineplex есть эндпоинт сеансов по площадке — добавляется
  как ещё один шаг в `MovieCheckRunner`.
