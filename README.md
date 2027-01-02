# EventServiceApi

Сервис событий и бронирований на ASP.NET Core Web API + EF Core + PostgreSQL.

## Архитектура решения (Clean Architecture)

Солюшен разделён на четыре проекта. Зависимости направлены строго «внутрь»:


| Слой | Проект | Назначение |
|---|---|---|
| **Domain** | `EventServiceApi.Domain` | Сущности (`Event`, `Booking`), перечисления (`BookingStatus`), доменные исключения (`NoAvailableSeatsException`, `NotFoundException`). Не зависит ни от чего внешнего. |
| **Application** | `EventServiceApi.Application` | Use cases (`EventService`, `BookingService`, `BookingBackgroundService`), DTO и **порты** — интерфейсы `IEventRepository`, `IBookingRepository`, `IEventService`, `IBookingService`. Зависит **только** от Domain. |
| **Infrastructure** | `EventServiceApi.Infrastructure` | Реализации портов: `EventRepository`, `BookingRepository`, `AppDbContext`, миграции, `DbSeeder`. Зависит от Application и Domain. |
| **Presentation** | `EventServiceApi` | Контроллеры, middleware обработки исключений, Swagger, composition root в `Program.cs`. Зависит от Application и Infrastructure. |

### Ключевое правило

`Application` **не должен** содержать ссылку на `Infrastructure` и не использовать EF Core / ASP.NET Core. Взаимодействие с БД идёт через интерфейсы-порты, реализации которых подставляются DI-контейнером в `Program.cs`.

### Создание новой миграции

Так как `AppDbContext` и миграции теперь находятся в `EventServiceApi.Infrastructure`, а точка входа — `EventServiceApi`:

```bash
dotnet ef migrations add <Name> \
  -p EventServiceApi.Infrastructure/EventServiceApi.Infrastructure.csproj \
  -s EventServiceApi/EventServiceApi.csproj

## Требования

- .NET 10 SDK
- PostgreSQL (для запуска приложения)
- Docker (для запуска интеграционных тестов через Testcontainers)

## Миграции базы данных

Схема БД управляется миграциями EF Core. Приложение применяет их автоматически
при старте через `ApplyMigrationsAndSeedAsync` (`EventServiceApi/Infrastructure/DependencyInjection.cs`).
После применения миграций, если таблица `Events` пуста, выполняется сидирование
тестовых событий (`DbSeeder.SeedEventsAsync`).

### Создание новой миграции

```bash
dotnet ef migrations add <Name>
```

## Ролевая модель и разграничение прав

В системе две роли: `User` и `Admin`.

| Действие | Аноним | User | Admin |
|---|---|---|---|
| `GET /events`, `GET /events/{id}` | ✅ | ✅ | ✅ |
| `POST /events`, `PUT /events/{id}`, `DELETE /events/{id}` | 401 | 403 | ✅ |
| `POST /events/{id}/book` | 401 | ✅ | ✅ |
| `GET /bookings/{id}` | 401 | ✅ | ✅ |
| `DELETE /bookings/{id}` | 401 | только своя (иначе 403) | любая |

Правила бронирования:
- нельзя бронировать событие, которое уже началось → **400**;
- не более **10 активных** (Pending + Confirmed) броней у одного пользователя → **409**;
- нет свободных мест → **409**;
- отмена чужой брони без прав администратора → **403**;
- повторная отмена → **400**.

## JWT: получение токена через Swagger

1. `POST /auth/register` с телом `{ "login": "admin", "password": "pass", "role": "Admin" }` → 204.
2. `POST /auth/login` с телом `{ "login": "admin", "password": "pass" }` → 200 `{ "token": "..." }`.
3. Нажмите **Authorize** в Swagger UI и вставьте токен (без префикса `Bearer`).
4. Теперь защищённые эндпоинты доступны с вашей ролью.

## Настройка JWT

Параметры задаются в `appsettings.json`, секция `Jwt`:
```
json
"Jwt": {
  "Secret": "…",
  "Issuer": "EventServiceApi",
  "Audience": "EventServiceApi.Client",
  "LifetimeMinutes": 60
}
```

## Инструкция по запуску проекта

1. Установите .NET SDK версии 10.0 или выше. Вы можете скачать его с официального сайта [.NET](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Склонируйте репозиторий проекта на ваш локальный компьютер.
3. Откройте терминал и перейдите в директорию проекта.
4. Выполните команду `dotnet restore`, чтобы восстановить все зависимости проекта.
5. Выполните команду `dotnet build`, чтобы собрать проект.
6. Выполните команду `dotnet run`, чтобы запустить проект.
7. Выполните команду `dotnet test`, чтобы запустить тесты.
8. После запуска проекта, вы сможете получить доступ к API по адресу `http://localhost:5263`.
9. Доступ к Swagger UI для тестирования API будет доступен по адресу `http://localhost:5263/swagger`.
10. Нужно добавить несколько событий в базу данных, чтобы проверить работу API. Вы можете использовать Swagger UI для добавления событий или использовать Postman для отправки POST-запросов на эндпоинт `/api/events`.
11. Для проверки наличия событий в базе данных, вы можете отправить GET-запрос на эндпоинт `/api/events` через Swagger UI или Postman.
12. Если хотить получить одно событие по его идентификатору, отправьте GET-запрос на эндпоинт `/api/events/{id}`, заменив `{id}` на идентификатор события.
13. Для изменения события, отправьте PUT-запрос на эндпоинт `/api/events/{id}`, заменив `{id}` на идентификатор события, и передайте обновленные данные события в теле запроса.
14. Для удаления события, отправьте DELETE-запрос на эндпоинт `/api/events/{id}`, заменив `{id}` на идентификатор события.
15. Эндпоинт `GET /events` поддерживает фильтрацию и пагинацию через query-параметры:
 

| Параметр   | Тип       | Обязательный | Описание                                        |
|------------|-----------|--------------|-------------------------------------------------|
| `title`    | string    | нет          | Фильтр по подстроке в названии события          |
| `from`     | datetime  | нет          | Нижняя граница даты начала события (включ.)     |
| `to`       | datetime  | нет          | Верхняя граница даты начала события (включ.)    |
| `page`     | int       | нет          | Номер страницы, начиная с 1 (по умолчанию 1)    |
| `pageSize` | int       | нет          | Размер страницы (по умолчанию 10, максимум 100) |

Ответ возвращается в формате `PaginatedResult<T>`:
<code>
<pre>
{
  "items": [
    {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "title": "Конференция",
      "startAt": "2026-11-01T10:00:00Z",
      "endAt": "2026-11-01T12:00:00Z"
    }
  ],
  "page": 1,
  "pageSize": 10,
  "totalCount": 42,
  "totalPages": 5
}
</pre>
</code>

Пример запроса:

<code><pre>
curl "http://localhost:5263/events?title=conf&from=2026-01-01&to=2026-12-31&page=1&pageSize=10"
</pre></code>

16. С помощью middleware все ошибки возвращаются в формате Problem Details (application/problem+json):


| Статус | Когда возвращается                                     | Пример title                   |
|--------|--------------------------------------------------------|--------------------------------|
| 400    | Некорректные параметры запроса / нарушение инвариантов | Некорректные параметры запроса |
| 404    | Событие не найдено                                     | Событие не найдено             |
| 500    | Внутренняя ошибка сервера                              | Внутренняя ошибка сервера      |

Пример ответа 400:

<code>
<pre>
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.1",
  "title": "Некорректные параметры запроса",
  "status": 400,
  "detail": "Параметр 'page' должен быть больше нуля.",
  "traceId": "00-8f1c...-01"
}
</pre></code>

Пример ответа 404:
<code>
<pre>
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.4",
  "title": "Not Found",
  "status": 404,
  "detail": "Событие не найдено",
  "traceId": "00-…-01"
}
</pre></code>

Детали исключений пишутся в лог, клиенту отдаётся только обезличенное сообщение.

17. ### Бронирование событий

**Модель Booking**
- `Id` (Guid)
- `EventId` (Guid)
- `Status` (BookingStatus): `Pending` → `Confirmed`
- `CreatedAt` (UTC)
- `ProcessedAt` (UTC, заполняется после обработки)

**Создание брони**
`POST /events/{id}/book` — создаёт бронь в статусе `Pending`.  
Если событие не найдено — `404 Not Found`.

**Получение брони**
`GET /bookings/{id}` — возвращает бронь по идентификатору.

**Фоновая обработка**
Фоновый сервис каждые 2 секунды выбирает все брони в статусе `Pending`,  
для каждой имитирует внешний вызов (задержка 2 секунды),  
переводит в `Confirmed` и фиксирует `ProcessedAt` в UTC.

18. ## Ограничение мест и конкурентное бронирование

### Модель события

| Поле | Тип | Описание |
|------|-----|----------|
| `TotalSeats` | int | Общее количество мест (обязательное, > 0) |
| `AvailableSeats` | int | Текущее количество свободных мест. При создании = `TotalSeats` |

### Коды ответа `POST /events/{id}/book`

| Код | Причина |
|-----|---------|
| 202 Accepted | Бронь создана и находится в обработке |
| 404 Not Found | Событие не существует |
| **409 Conflict** | Свободных мест нет (`NoAvailableSeatsException`) |

### Использованные примитивы синхронизации

| Где | Примитив | Зачем |
|-----|----------|-------|
| `Event.TryReserveSeats` | `lock` в `BookingService` | Проверка остатка и уменьшение выполняются внутри критической секции |
| `Event.ReleaseSeats` | `Interlocked.Add` | Потокобезопасное увеличение счётчика |
| `BookingService.CreateBookingAsync` | `lock (_bookingLock)` | Сериализация критической секции «прочитать событие → зарезервировать место → сохранить бронь». Исключает овербукинг при одновременных запросах |
| `BookingBackgroundService` | `SemaphoreSlim(1,1)` | Асинхронный мьютекс — `lock` нельзя использовать с `await` |

### Пример: овербукинг

Событие на 3 места. Одновременно приходит 10 запросов на бронирование.

* 3 запроса получают `202 Accepted`, `AvailableSeats` уменьшается 3 → 2 → 1 → 0.
* 7 запросов получают `409 Conflict` с телом `ProblemDetails`.
* После обработки в фоне все 3 брони переходят в `Confirmed`.