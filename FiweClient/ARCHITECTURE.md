# FiweClient — Документация проекта

## Обзор

**FiweClient** — кроссплатформенный мессенджер с end-to-end шифрованием (E2EE), написанный на C# (.NET 8) с использованием Avalonia UI. Приложение работает на Windows/Linux/macOS и Android.

Репозиторий содержит три основных проекта:

| Проект | Назначение |
|--------|-----------|
| `FiweClient/` (`FiweClient.App.csproj`) | Основное приложение: UI, ViewModels, сервисы |
| `FiweClient.Crypto/` | Библиотека криптографии (X25519 + AES-256-GCM) |
| `FiweClient.Droid/` | Android-точка входа (тонкая обёртка над `FiweClient.App`) |

Решение: `FiweClient/FiweClient.sln`

---

## Технологический стек

| Слой | Технология |
|------|-----------|
| UI-фреймворк | Avalonia 11.1, Fluent-тема, скомпилированные байндинги |
| MVVM | CommunityToolkit.Mvvm (`[ObservableProperty]`, `[RelayCommand]`) |
| DI-контейнер | `Microsoft.Extensions.DependencyInjection` |
| Realtime-связь | SignalR (`Microsoft.AspNetCore.SignalR.Client`) → `/chatHub` |
| Криптография | BouncyCastle (X25519 ECDH, AES-256-GCM) |
| API | REST HTTP через `IHttpClientFactory`, base URL: Azure Italy North |

---

## Архитектура

### Паттерны и принципы

- **MVVM** — каждый экран имеет пару `View.axaml` + `ViewModel.cs`
- **DI + интерфейсы** — все сервисы регистрируются в `App.axaml.cs → ConfigureServices`; зависимости передаются через конструкторы
- **NavigationService** — устанавливает `MainWindowViewModel.CurrentView`; Avalonia находит нужный `View` через `DataTemplate` в AXAML автоматически
- **Платформенный код** — `#if ANDROID` разделяет хранилище файлов (`%AppData%/Fiwe/` vs `FilesDir`) и реализацию QR-сканера

### Жизненный цикл при старте

```
App.OnFrameworkInitializationCompleted
 ├── ConfigureServices()          — строим DI-контейнер
 ├── Создаём MainWindow / MainView (зависит от платформы)
 └── TryAutoLoginAsync()
      ├── appSettings.LoadAsync()  — загружаем настройки (UTC-offset)
      ├── tokenStorage.LoadAsync() — читаем session.json с диска
      │
      ├─[токен валиден]──────────────────────────────────────────────
      │   ├─ [нет ключей на устройстве] → KeyTransferView (перенос ключей)
      │   └─ [ключи есть] → SignalR.ConnectAsync() → ShellView
      │
      └─[токен невалиден / отсутствует] → LoginView
```

---

## Навигация

Два уровня:

1. **Корневой** (`NavigationService` → `MainWindowViewModel.CurrentView`):
   - `LoginView` → `RegisterView` → `ShellView` (или `KeyTransferView`)

2. **Внутри Shell** (`ShellViewModel.CurrentContent`):
   - Chats (`ChatListView`, открытый чат — `ChatListViewModel.ActiveChat` → `ChatView` в правой панели)
   - Contacts (`ContactListView` / `AddContactView`)
   - Settings (`SettingsView` / `QrGeneratorView`)

Раздел «Чаты» двухпанельный: список слева, открытый чат справа. Уже 720 px (телефон, узкое окно)
показывается что-то одно — переключение в `ChatListView.axaml.cs → UpdateLayoutMode`.
Открытый чат при закрытии или переключении вызывает `ChatViewModel.Deactivate()` и отписывается от SignalR.

---

## Дизайн-система

Все цвета, иконки и общие стили лежат в `Styles/`, экраны их только используют:

| Файл | Что внутри |
|------|-----------|
| `Styles/FiweTheme.axaml` | Палитра: кисти `AppBackgroundBrush`, `SurfaceBrush`, `AccentBrush`, `TextSecondaryBrush` и т.д. для светлой и тёмной темы |
| `Styles/FiweIcons.axaml` | Векторные иконки (`IconChat`, `IconSend`, …) для `PathIcon` |
| `Styles/FiweStyles.axaml` | Классы: `Button.primary/.secondary/.ghost/.icon/.link/.nav`, `TextBlock.h1/.h2/.h3/.caption/.section`, `Border.card/.notice/.header`, `ListBox.list`, `ToggleButton.tab` |
| `Controls/AvatarView.cs` | Круглый аватар: инициалы на цветном фоне или картинка (`Source`) |

Цвета берутся только через `{DynamicResource ...}` — тогда тема (Настройки → Оформление, `AppSettings.Theme`)
переключается на лету.


---

## Слои приложения

### ViewModels

| ViewModel | Lifetime | Ответственность |
|-----------|----------|----------------|
| `MainWindowViewModel` | Singleton | Хранит `CurrentView` — текущий активный экран |
| `ShellViewModel` | Singleton | Shell-оболочка, `CurrentContent` для правой панели |
| `ChatListViewModel` | Singleton | Список чатов, подписка на SignalR-события |
| `ChatViewModel` | Transient | Один чат: отправка/получение/расшифровка сообщений |
| `ContactListViewModel` | Singleton | Список контактов |
| `AddContactViewModel` | Transient | Поиск и добавление контакта |
| `LoginViewModel` | Transient | Форма входа |
| `RegisterViewModel` | Transient | Форма регистрации |
| `SettingsViewModel` | Transient | Настройки (UTC-offset) |
| `KeyTransferViewModel` | Transient | Перенос E2EE-ключей на новое устройство через QR |
| `QrGeneratorViewModel` | Transient | Генерация QR-кода с публичным ключом |

### Сервисы

| Интерфейс | Реализация | Lifetime | Описание |
|-----------|-----------|---------|----------|
| `ISessionService` | `SessionService` | Singleton | Текущая сессия: userId, username, JWT |
| `ITokenStorage` | `TokenStorage` | Singleton | Сохранение/чтение `session.json` |
| `IRealtimeService` | `SignalRService` | Singleton | WebSocket-соединение с `/chatHub` |
| `INavigationService` | `NavigationService` | Singleton | Навигация между экранами |
| `ICryptoService` | `CryptoService` | Singleton | X25519 + AES-256-GCM |
| `IKeyStorageService` | `KeyStorageService` | Singleton | Хранение зашифрованной ключевой пары на диске |
| `ISharedSecretCache` | `SharedSecretCache` | Singleton | Кеш вычисленных ECDH-секретов на время сессии |
| `IAppSettingsService` | `AppSettingsService` | Singleton | Настройки (`appsettings.json`): UTC-offset |
| `IAuthApiService` | `AuthApiService` | Transient | REST: login, register |
| `IMessageApiService` | `MessageApiService` | Transient | REST: получение/отправка сообщений |
| `IContactApiService` | `ContactApiService` | Transient | REST: контакты |
| `IUserApiService` | `UserApiService` | Transient | REST: поиск пользователей, публичные ключи |
| `IQrScannerService` | `AndroidQrScannerService` / `DesktopQrScannerService` | Singleton | Сканирование QR-кода |

---

## E2EE Криптография (`FiweClient.Crypto`)

### Схема

```
Генерация ключей (один раз на устройство):
  X25519KeyPairGenerator → (PublicKey, PrivateKey)
  PublicKey  → публикуется на сервере
  PrivateKey → шифруется AES-256-GCM (ключ = PBKDF2-SHA256 из пароля, 100к итераций)
               и сохраняется в файл {userId}.dat

Общий секрет (на каждый контакт, кешируется):
  SharedSecret = ECDH(MyPrivate, ContactPublic)  → SHA-256 → 32 байта
  Свойство ECDH: оба участника получают одинаковый секрет без его передачи по сети

Шифрование сообщения:
  Nonce (12 байт, случайный) + AES-256-GCM(plaintext, SharedSecret)
  Формат: [12 байт nonce][ciphertext + 16 байт GCM-тег]  → base64

Расшифровка:
  base64 → разбить на nonce + ciphertext → AES-256-GCM decrypt
  При подделке/неверном ключе — InvalidCipherTextException
```

Сервер **никогда не видит** plaintext — только зашифрованный base64.

---

## SignalR (реалтайм)

```
Клиент подключается: /chatHub?access_token=<JWT>
При открытии чата: InvokeAsync("JoinChat", chatId)

Сервер вызывает: ReceiveMessage(chatId, recipients[], messageId)
ChatViewModel:
  1. Проверяет, что session.UserId есть в recipients
  2. Получает зашифрованное тело по messageId через REST
  3. Расшифровывает через ICryptoService
  4. Добавляет в список сообщений через Dispatcher.UIThread
```

При обрыве соединения — `WithAutomaticReconnect()` переподключает автоматически.

---

## REST API

Base URL: `https://fiwe-api-dgabh9axgnhagqhg.italynorth-01.azurewebsites.net/`

Все запросы через `BaseApiService`, который добавляет `Authorization: Bearer <token>`.

### Основные DTO

```csharp
// Авторизация
record LoginRequest(string UserName, string Password);
record LoginResponse(string Token);

// Чаты
record ChatDto(string ChatId, string Name, string? PictureUrl,
               DateTime LastActiveDateTime, string? LastMessagePreview, string? RecipientId);

// Сообщения (тело — зашифрованный base64)
record MessageDto(DateTime SentAt, string SenderObjectId, string MessageBody);
record SendMessageRequest(string ChatId, string MessageBody);

// Публичные ключи
record SetPublicKeyRequest(string PublicKeyBase64);
record PublicKeyResponse(string PublicKeyBase64);
```

---

## Аутентификация и сессия

1. После login сервер возвращает JWT
2. `LoginViewModel` извлекает `userId` из claim `nameid`/`nameidentifier`
3. Сессия сохраняется в `session.json` через `ITokenStorage`
4. При следующем запуске `TryAutoLoginAsync` проверяет `exp > now + 1мин`
5. Если токен протух — `session.json` очищается, пользователь идёт на LoginView

---

## Хранилище файлов

| Платформа | Путь |
|-----------|------|
| Desktop | `%AppData%/Fiwe/` |
| Android | `Context.FilesDir` |

Файлы в директории:
- `session.json` — JWT + userId + username
- `appsettings.json` — настройки (UTC-offset)
- `{userId}.dat` — зашифрованная ключевая пара X25519

---

## Сборка и запуск

```bash
# Desktop
dotnet build FiweClient/FiweClient.sln
dotnet run --project FiweClient/FiweClient.App.csproj

# Android APK
dotnet build FiweClient.Droid/FiweClient.Droid.csproj -f net10.0-android
```

Тестов нет. Проверка — ручная через запуск приложения.

---

## Аватары (#42)

Аватар — обычная картинка из `Images/Upload`, публичная (не шифруется), как и вложения.

1. Настройки → «Фото» (или клик по аватару): выбор файла → `AvatarService.PrepareForUpload` обрезает по центру до квадрата 320×320 PNG.
2. `Images/Upload` → `imageId` → `Users/SetAvatar` (сервер проверяет, что картинку загрузил этот же пользователь) → в `UserDto.AvatarUrls` добавляется `Images/{imageId}/Download`.
3. «Убрать» → `Users/RemoveAvatar` очищает `AvatarUrls`.

Где сервер отдаёт аватары: `Users/{userId}/Avatar` (свой — по своему userId), `ChatDto.PictureUrl` в списке чатов (аватар собеседника), `UserSearchResult.AvatarUrl` в поиске контактов.
На клиенте `IAvatarService` скачивает их с кэшем в памяти, `AvatarView.Source` показывает картинку вместо инициалов.

---

## Папки чатов (#41)

Папки хранятся на устройстве, отдельно для каждого аккаунта: `folders-{userId}.json` рядом с `appsettings.json`
(`IChatFolderService`). На сервер не уходят — на другом устройстве папки свои.

- Вкладки над списком чатов: «Все чаты» + папки пользователя (`ChatListViewModel.Folders`), выбранная фильтрует список вместе с поиском.
- «+» — строка ввода названия (Enter — сохранить, Esc — отмена). Правый клик / долгое нажатие по вкладке — переименовать или удалить.
- Правый клик / долгое нажатие по чату — меню:
  - «Скопировать публичное имя» собеседника (сервер отдаёт его в `ChatDto.RecipientPublicName`) — чтобы поделиться контактом;
  - «В папку ▸» с галочками: клик добавляет чат в папку или убирает из неё; чат может быть в нескольких папках;
  - «Удалить контакт» с подтверждением: `Contacts/DeleteContact` помечает контакт удалённым и скрывает диалог только у этого пользователя (`ChatModelDto.HiddenForUserObjectIds`). Переписка остаётся; новое сообщение или повторное добавление контакта возвращает чат.
