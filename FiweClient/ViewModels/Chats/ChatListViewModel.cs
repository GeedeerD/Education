using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FiweClient.Services.Api;
using FiweClient.Services.AppActivity;
using FiweClient.Services.Avatars;
using FiweClient.Services.Folders;
using FiweClient.Services.Navigation;
using FiweClient.Services.Realtime;
using FiweClient.Services.Session;
using FiweClient.Services.Settings;

namespace FiweClient.ViewModels.Chats;

public partial class MessageBubbleViewModel : ObservableObject
{
    public string MessageId { get; init; } = "";
    public string Text { get; init; } = "";
    public string SenderId { get; init; } = "";
    public DateTime SentAt { get; init; }
    public bool IsMine { get; init; }
    public double UtcOffsetHours { get; init; }
    public string TimeLabel => SentAt.AddHours(UtcOffsetHours).ToString("HH:mm");

    /// <summary>Вложенные изображения (пусто — обычное текстовое сообщение). Text у такого сообщения — подпись.</summary>
    public IReadOnlyList<MessageImageViewModel> Images { get; init; } = [];
    public bool IsImage => Images.Count > 0;
    public bool IsSingleImage => Images.Count == 1;
    public bool IsAlbum => Images.Count > 1;
    public MessageImageViewModel? FirstImage => Images.Count > 0 ? Images[0] : null;
    public bool HasText => !string.IsNullOrEmpty(Text);

    /// <summary>Отправлено «без форматирования» — текст показывается как есть, без разбора Markdown.</summary>
    public bool IsPlainText { get; init; }
    public bool ShowMarkdown => HasText && !IsPlainText;
    public bool ShowPlainText => HasText && IsPlainText;

    /// <summary>Короткое представление сообщения для панели ответа и копирования.</summary>
    public string PreviewText => !IsImage
        ? Text
        : HasText ? $"📷 {Text}" : Images.Count == 1 ? "📷 Фото" : $"📷 Фото ({Images.Count})";

    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _isSelectionMode;
}

/// <summary>Одно изображение внутри сообщения. Bitmap догружается с сервера асинхронно.</summary>
public partial class MessageImageViewModel : ObservableObject
{
    public string ImageId { get; init; } = "";

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private Bitmap? _bitmap;

    public bool HasBitmap => Bitmap is not null;
    partial void OnBitmapChanged(Bitmap? value) => OnPropertyChanged(nameof(HasBitmap));
}

/// <summary>Изображение, выбранное для отправки, но ещё не отправленное (предпросмотр над полем ввода).</summary>
public class PendingAttachmentViewModel
{
    public required byte[] Bytes { get; init; }
    public required string FileName { get; init; }
    public required string ContentType { get; init; }
    public required Bitmap Thumbnail { get; init; }
}

public partial class ChatPreviewViewModel : ObservableObject
{
    public string ChatId { get; init; } = "";
    public string Name { get; init; } = "";
    public string? LastMessage { get; init; }
    public DateTime LastActive { get; init; }
    public string? ContactUserId { get; init; }

    /// <summary>Публичное имя собеседника (им можно поделиться); null — у «Notes» или старая версия сервера.</summary>
    public string? RecipientPublicName { get; init; }
    public double UtcOffsetHours { get; init; }

    /// <summary>Аватар собеседника: относительный URL от сервера (ChatDto.PictureUrl) или null.</summary>
    public string? PictureUrl { get; init; }

    /// <summary>Скачанный аватар; пока null — в списке показываются инициалы.</summary>
    [ObservableProperty] private Bitmap? _avatar;

    /// <summary>Непрочитанные сообщения в чате (#56); 0 — счётчик не показывается.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread), nameof(UnreadLabel))]
    private int _unreadCount;

    public bool HasUnread => UnreadCount > 0;
    public string UnreadLabel => UnreadCount > 99 ? "99+" : UnreadCount.ToString();

    /// <summary>Сегодня — время, на этой неделе — день недели, раньше — дата.</summary>
    public string TimeLabel
    {
        get
        {
            var local = LastActive.AddHours(UtcOffsetHours);
            var today = DateTime.UtcNow.AddHours(UtcOffsetHours).Date;
            if (local.Date == today) return local.ToString("HH:mm");
            if (local.Date > today.AddDays(-7)) return local.ToString("ddd", Ru);
            return local.ToString(local.Year == today.Year ? "d MMM" : "dd.MM.yy", Ru);
        }
    }

    private static readonly System.Globalization.CultureInfo Ru = new("ru-RU");
}

/// <summary>
/// Вкладка папки над списком чатов (issue #41). Первая вкладка — «Все чаты» (Model == null),
/// остальные — папки пользователя.
/// </summary>
public partial class ChatFolderViewModel : ObservableObject
{
    public const string AllChatsName = "Все чаты";

    public ChatFolderViewModel(ChatFolder? model)
    {
        Model = model;
        _name = model?.Name ?? AllChatsName;
    }

    /// <summary>Сохраняемая папка; null — вкладка «Все чаты».</summary>
    public ChatFolder? Model { get; }

    public bool IsAll => Model is null;

    [ObservableProperty] private string _name;
    [ObservableProperty] private bool _isSelected;

    public bool Contains(string chatId) => IsAll || Model!.ChatIds.Contains(chatId);
}

public partial class ChatListViewModel : ObservableObject
{
    private readonly IMessageApiService _messageApi;
    private readonly IAppSettingsService _appSettings;
    private readonly IAvatarService _avatars;
    private readonly IChatFolderService _folderService;
    private readonly ISessionService _session;
    private readonly IContactApiService _contactApi;
    private readonly IRealtimeService _realtime;
    private readonly IAppActivityService _activity;

    // Полный список с сервера; Chats — отфильтрованный поиском
    private List<ChatPreviewViewModel> _allChats = [];

    [ObservableProperty] private ObservableCollection<ChatPreviewViewModel> _chats = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    private bool _isBusy;

    [ObservableProperty] private ChatPreviewViewModel? _selectedChat;
    [ObservableProperty] private string _searchQuery = "";
    [ObservableProperty] private string? _errorMessage;

    /// <summary>Чат, открытый справа от списка (null — показывается заглушка «Выберите чат»).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveChat))]
    private ChatViewModel? _activeChat;

    public bool HasActiveChat => ActiveChat is not null;

    public bool ShowEmptyState => !IsBusy && Chats.Count == 0;

    public string EmptyStateText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SearchQuery))
                return "Ничего не найдено";
            if (!SelectedFolder.IsAll)
                return $"В папке «{SelectedFolder.Name}» пока нет чатов. Нажмите на чат во «Всех чатах» правой кнопкой " +
                       "(на телефоне — долгим нажатием) и выберите эту папку.";
            return "Пока нет чатов. Найдите собеседника в разделе «Контакты».";
        }
    }

    public bool ShowFindContactButton => SelectedFolder.IsAll && string.IsNullOrWhiteSpace(SearchQuery);

    public ChatListViewModel(
        IMessageApiService messageApi,
        IAppSettingsService appSettings,
        IAvatarService avatars,
        IChatFolderService folderService,
        ISessionService session,
        IContactApiService contactApi,
        IRealtimeService realtime,
        IAppActivityService activity)
    {
        _messageApi = messageApi;
        _appSettings = appSettings;
        _avatars = avatars;
        _folderService = folderService;
        _session = session;
        _contactApi = contactApi;
        _realtime = realtime;
        _activity = activity;

        Folders = [new ChatFolderViewModel(null) { IsSelected = true }];
        _selectedFolder = Folders[0];

        // ViewModel — синглтон: подписки живут всё время работы приложения
        _realtime.MessageReceived += OnMessageReceived;
        _realtime.ChatRead += OnChatRead;
        _realtime.Reconnected += OnReconnected;
        _activity.ActiveChanged += OnAppActiveChanged;
    }

    // ── Папки чатов (#41) ─────────────────────────────────────────

    /// <summary>Вкладки над списком: «Все чаты» и папки пользователя.</summary>
    public ObservableCollection<ChatFolderViewModel> Folders { get; }

    /// <summary>Папки пользователя без «Все чаты» — для меню «В папку» у чата.</summary>
    public IEnumerable<ChatFolderViewModel> UserFolders => Folders.Where(f => !f.IsAll);

    [ObservableProperty] private ChatFolderViewModel _selectedFolder;

    // Для какого аккаунта загружены папки (ViewModel — синглтон и переживает смену пользователя)
    private string? _foldersUserId;

    partial void OnSelectedFolderChanged(ChatFolderViewModel value)
    {
        foreach (var folder in Folders)
            folder.IsSelected = ReferenceEquals(folder, value);
        ApplyFilter();
    }

    [RelayCommand]
    private void SelectFolder(ChatFolderViewModel? folder)
    {
        if (folder is not null)
            SelectedFolder = folder;
    }

    // Строка ввода имени папки под вкладками: создание новой или переименование
    private ChatFolderViewModel? _editingFolder;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FolderEditorWatermark))]
    private bool _isFolderEditorOpen;

    [ObservableProperty] private string _folderEditorText = "";

    public string FolderEditorWatermark => _editingFolder is null ? "Название новой папки" : "Новое название папки";

    public const int MaxFolderNameLength = 32;

    [RelayCommand]
    private void StartCreateFolder()
    {
        _editingFolder = null;
        FolderEditorText = "";
        IsFolderEditorOpen = true;
        OnPropertyChanged(nameof(FolderEditorWatermark));
    }

    public void StartRenameFolder(ChatFolderViewModel folder)
    {
        if (folder.IsAll) return;
        _editingFolder = folder;
        FolderEditorText = folder.Name;
        IsFolderEditorOpen = true;
        OnPropertyChanged(nameof(FolderEditorWatermark));
    }

    [RelayCommand]
    private void CancelFolderEditor() => IsFolderEditorOpen = false;

    [RelayCommand]
    private async Task SaveFolderEditorAsync()
    {
        var name = FolderEditorText.Trim();
        if (name.Length == 0) return;
        if (name.Length > MaxFolderNameLength) name = name[..MaxFolderNameLength];

        if (_editingFolder is null)
        {
            var folder = new ChatFolderViewModel(new ChatFolder { Name = name });
            Folders.Add(folder);
            SelectedFolder = folder;
        }
        else
        {
            _editingFolder.Name = name;
            _editingFolder.Model!.Name = name;
            OnPropertyChanged(nameof(EmptyStateText));
        }

        IsFolderEditorOpen = false;
        await SaveFoldersAsync();
    }

    public async Task DeleteFolderAsync(ChatFolderViewModel folder)
    {
        if (folder.IsAll) return;

        if (ReferenceEquals(SelectedFolder, folder))
            SelectedFolder = Folders[0];
        Folders.Remove(folder);
        await SaveFoldersAsync();
    }

    /// <summary>Добавить чат в папку или убрать из неё (меню «В папку» у чата).</summary>
    public async Task ToggleChatInFolderAsync(ChatPreviewViewModel chat, ChatFolderViewModel folder)
    {
        if (folder.IsAll) return;

        var ids = folder.Model!.ChatIds;
        if (!ids.Remove(chat.ChatId))
            ids.Add(chat.ChatId);

        if (ReferenceEquals(SelectedFolder, folder))
            ApplyFilter();
        await SaveFoldersAsync();
    }

    private async Task LoadFoldersAsync()
    {
        var userId = _session.UserId;
        if (string.IsNullOrEmpty(userId) || userId == _foldersUserId) return;
        _foldersUserId = userId;

        var saved = await _folderService.LoadAsync(userId);
        ResetFolders();
        foreach (var folder in saved)
            Folders.Add(new ChatFolderViewModel(folder));
    }

    private async Task SaveFoldersAsync()
    {
        if (string.IsNullOrEmpty(_foldersUserId)) return;
        try
        {
            await _folderService.SaveAsync(_foldersUserId, UserFolders.Select(f => f.Model!).ToList());
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Не удалось сохранить папки: {ex.Message}";
        }
    }

    private void ResetFolders()
    {
        while (Folders.Count > 1)
            Folders.RemoveAt(Folders.Count - 1);
        SelectedFolder = Folders[0];
        IsFolderEditorOpen = false;
    }

    /// <summary>Аватары догружаются фоном после списка, чтобы он не ждал картинок.</summary>
    private async Task LoadAvatarAsync(ChatPreviewViewModel chat)
    {
        var bitmap = await _avatars.GetAsync(chat.PictureUrl);
        chat.Avatar = bitmap;
        if (ActiveChat?.ChatId == chat.ChatId)
            ActiveChat.ChatAvatar = bitmap;
    }

    [RelayCommand]
    public async Task LoadChatsAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            await LoadFoldersAsync();
            var dtos = await _messageApi.GetAllMyChatsAsync();
            _allChats = dtos
                .Select(d => new ChatPreviewViewModel
                {
                    ChatId = d.ChatId,
                    Name = d.Name ?? "Без имени",
                    LastMessage = d.LastMessagePreview,
                    LastActive = DateTime.SpecifyKind(d.LastActiveDateTime, DateTimeKind.Utc),
                    ContactUserId = d.RecipientId,
                    RecipientPublicName = d.RecipientPublicName,
                    PictureUrl = d.PictureUrl,
                    UtcOffsetHours = _appSettings.UtcOffsetHours,
                    UnreadCount = IsChatOnScreen(d.ChatId) ? 0 : d.UnreadCount,
                })
                .OrderByDescending(c => c.LastActive)
                .ToList();
            ApplyFilter();
            UpdateUnreadMarkers();

            foreach (var chat in _allChats.Where(c => !string.IsNullOrEmpty(c.PictureUrl)))
                _ = LoadAvatarAsync(chat);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Не удалось загрузить чаты: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var q = SearchQuery.Trim();
        var folder = SelectedFolder;
        var filtered = _allChats
            .Where(c => folder.Contains(c.ChatId))
            .Where(c => q.Length == 0 || c.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Не теряем выделение открытого чата при фильтрации
        var activeId = ActiveChat?.ChatId;
        Chats = new ObservableCollection<ChatPreviewViewModel>(filtered);
        SelectedChat = Chats.FirstOrDefault(c => c.ChatId == activeId);

        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(EmptyStateText));
        OnPropertyChanged(nameof(ShowFindContactButton));
    }

    /// <summary>Клик по чату в списке — открываем его справа.</summary>
    partial void OnSelectedChatChanged(ChatPreviewViewModel? value)
    {
        if (value is null || value.ChatId == ActiveChat?.ChatId) return;
        OpenChat(value.ChatId, value.Name, value.ContactUserId);
    }

    /// <summary>Открыть чат в правой панели (из списка или из другого раздела через Shell).</summary>
    public void OpenChat(string chatId, string chatName, string? contactUserId = null)
    {
        if (ActiveChat?.ChatId == chatId) return;

        if (App.Services.GetService(typeof(ChatViewModel)) is not ChatViewModel vm) return;

        ActiveChat?.Deactivate();
        vm.Initialize(chatId, chatName, contactUserId);
        vm.CloseRequested += CloseChat;
        vm.MessagesLoaded += OnActiveChatMessagesLoaded;
        ActiveChat = vm;
        UpdateUnreadMarkers();

        var preview = Chats.FirstOrDefault(c => c.ChatId == chatId);
        vm.ChatAvatar = preview?.Avatar;
        if (!ReferenceEquals(SelectedChat, preview))
            SelectedChat = preview;
    }

    [RelayCommand]
    public void CloseChat()
    {
        ActiveChat?.Deactivate();
        ActiveChat = null;
        SelectedChat = null;
    }

    /// <summary>Сброс при выходе из аккаунта: ViewModel — синглтон и переживает смену пользователя.</summary>
    public void Reset()
    {
        CloseChat();
        _allChats = [];
        SearchQuery = "";
        Chats = [];
        _foldersUserId = null;
        ResetFolders();
        ContactToDelete = null;
        UpdateUnreadMarkers();
    }

    // ── Непрочитанные сообщения (#56) ─────────────────────────────
    // Счётчик у каждого чата приходит с сервера (GetAllMyChats), растёт от входящих сообщений
    // и сбрасывается событием ChatRead — его сервер шлёт всем устройствам пользователя,
    // так прочитанное на одном устройстве гасит счётчики и маркеры на остальных.
    // Чат считается прочитанным, только пока пользователь его действительно видит (IsChatOnScreen).

    /// <summary>Есть ли непрочитанные хоть в одном чате — точка у «Чатов» в боковой панели.</summary>
    [ObservableProperty] private bool _hasUnreadMessages;

    /// <summary>Узкий режим (телефон): на экране либо список, либо чат. Выставляет ChatListView.</summary>
    [ObservableProperty] private bool _isCompactLayout;

    partial void OnIsCompactLayoutChanged(bool value) => UpdateUnreadMarkers();

    /// <summary>
    /// Раздел «Чаты» на экране, а не Контакты / Настройки. Выставляет ChatListView.
    /// Возвращение в раздел заново загружает открытый чат, и после загрузки он отмечается прочитанным.
    /// </summary>
    public bool IsOnScreen { get; set; }

    /// <summary>Пользователь видит этот чат: он открыт, раздел «Чаты» на экране и приложение активно.</summary>
    private bool IsChatOnScreen(string chatId) =>
        ActiveChat?.ChatId == chatId && IsOnScreen && _activity.IsActive;

    private ChatPreviewViewModel? FindChat(string chatId) => _allChats.FirstOrDefault(c => c.ChatId == chatId);

    private void SetUnreadCount(ChatPreviewViewModel chat, int count)
    {
        chat.UnreadCount = count;
        UpdateUnreadMarkers();
    }

    /// <summary>
    /// Число непрочитанных от сервера. У чата, который пользователь сейчас видит, счётчика нет:
    /// всё, что в нём появляется, сразу отмечается прочитанным, а ответы на отметки могут прийти не по порядку.
    /// </summary>
    private void ApplyServerUnreadCount(string chatId, int count)
    {
        if (FindChat(chatId) is { } chat)
            SetUnreadCount(chat, IsChatOnScreen(chatId) ? 0 : count);
    }

    private void UpdateUnreadMarkers()
    {
        HasUnreadMessages = _allChats.Any(c => c.HasUnread);

        // На телефоне открытый чат закрывает список — о непрочитанных в других чатах говорит точка на «назад»
        if (ActiveChat is { } active)
            active.HasUnreadElsewhere = IsCompactLayout && _allChats.Any(c => c.HasUnread && c.ChatId != active.ChatId);
    }

    private void OnMessageReceived(string chatId, IEnumerable<string> recipients, string messageId)
    {
        // Своё сообщение (с этого или другого устройства) непрочитанным не бывает
        var userId = _session.UserId;
        if (string.IsNullOrEmpty(userId) || !recipients.Contains(userId)) return;

        // SignalR вызывает обработчики не в UI-потоке
        Dispatcher.UIThread.Post(() =>
        {
            if (FindChat(chatId) is not { } chat)
            {
                // Новый собеседник или вернувшийся скрытый диалог — перечитываем список вместе со счётчиками
                _ = LoadChatsAsync();
                return;
            }

            if (IsChatOnScreen(chatId))
                _ = MarkAsReadAsync(chatId, messageId);
            else
                SetUnreadCount(chat, chat.UnreadCount + 1);
        });
    }

    private void OnChatRead(string chatId, int unreadCount) =>
        Dispatcher.UIThread.Post(() => ApplyServerUnreadCount(chatId, unreadCount));

    private void OnReconnected() =>
        Dispatcher.UIThread.Post(() => _ = CatchUpAfterMissedEventsAsync());

    private void OnActiveChatMessagesLoaded()
    {
        if (ActiveChat is { } active && IsChatOnScreen(active.ChatId) && active.LastMessageId is { } lastId)
            _ = MarkAsReadAsync(active.ChatId, lastId);
    }

    private void OnAppActiveChanged(bool isActive)
    {
        if (isActive)
            Dispatcher.UIThread.Post(() => _ = OnAppActivatedAsync());
    }

    private async Task OnAppActivatedAsync()
    {
        if (string.IsNullOrEmpty(_session.UserId)) return;

        // Пока приложение было в фоне, связь могла оборваться насовсем — тогда события за это время потеряны
        if (await _realtime.EnsureConnectedAsync())
        {
            await CatchUpAfterMissedEventsAsync();
            return;
        }

        // Сообщения, пришедшие в открытый чат, пока окно было неактивно, пользователь видит только сейчас
        if (ActiveChat is { } active && IsChatOnScreen(active.ChatId)
            && FindChat(active.ChatId) is { HasUnread: true }
            && active.LastMessageId is { } lastId)
            await MarkAsReadAsync(active.ChatId, lastId);
    }

    /// <summary>Связь восстановилась после обрыва: перечитываем счётчики и историю открытого чата.</summary>
    private async Task CatchUpAfterMissedEventsAsync()
    {
        if (string.IsNullOrEmpty(_session.UserId)) return;

        await LoadChatsAsync();

        // После загрузки истории MessagesLoaded отметит чат прочитанным, если пользователь его видит
        if (ActiveChat is { } active && IsOnScreen)
            await active.LoadMessagesAsync();
    }

    /// <summary>Отметить чат прочитанным до messageId: счётчик гаснет сразу, остаток уточняет сервер.</summary>
    private async Task MarkAsReadAsync(string chatId, string messageId)
    {
        if (FindChat(chatId) is { } chat)
            SetUnreadCount(chat, 0);

        try
        {
            ApplyServerUnreadCount(chatId, await _messageApi.MarkAsReadAsync(messageId));
        }
        catch
        {
            // Нет сети или сервер ещё без отметок прочтения — на этом устройстве чат уже прочитан
        }
    }

    // ── Публичное имя собеседника ─────────────────────────────────

    /// <summary>Короткое зелёное сообщение над списком («скопировано»); само пропадает через несколько секунд.</summary>
    [ObservableProperty] private string? _infoMessage;

    private CancellationTokenSource? _infoCts;

    public async void ShowInfo(string message)
    {
        _infoCts?.Cancel();
        var cts = _infoCts = new CancellationTokenSource();
        ErrorMessage = null;
        InfoMessage = message;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), cts.Token);
            InfoMessage = null;
        }
        catch (TaskCanceledException)
        {
            // Показали новое сообщение — старое уже заменено
        }
    }

    /// <summary>«Скопировать публичное имя», а имени нет: объясняем, почему.</summary>
    public void ReportPublicNameUnavailable(ChatPreviewViewModel chat)
    {
        InfoMessage = null;
        var isNotes = string.IsNullOrEmpty(chat.ContactUserId) || chat.ContactUserId.All(c => c == '0');
        ErrorMessage = isNotes
            ? "Невозможно скопировать публичное имя: это ваши заметки, у них нет собеседника."
            : "Невозможно скопировать публичное имя: сервер его не прислал. Скорее всего, на сервере старая версия — его нужно обновить.";
    }

    // ── Удаление контакта ─────────────────────────────────────────
    // Из меню чата: сначала спрашиваем подтверждение, потом удаляем.

    /// <summary>Чат, для которого показано подтверждение «Удалить контакт?»; null — подтверждение скрыто.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDeleteConfirmOpen), nameof(DeleteConfirmText))]
    private ChatPreviewViewModel? _contactToDelete;

    [ObservableProperty] private bool _isDeletingContact;

    public bool IsDeleteConfirmOpen => ContactToDelete is not null;

    public string DeleteConfirmText => ContactToDelete is null
        ? ""
        : $"Удалить контакт «{ContactToDelete.Name}»? Чат пропадёт из вашего списка, у собеседника он останется. " +
          "Если собеседник напишет снова или вы снова добавите его, чат вернётся вместе с перепиской.";

    public void RequestDeleteContact(ChatPreviewViewModel chat) => ContactToDelete = chat;

    [RelayCommand]
    private void CancelDeleteContact() => ContactToDelete = null;

    [RelayCommand]
    private async Task ConfirmDeleteContactAsync()
    {
        if (ContactToDelete is not { } chat) return;

        IsDeletingContact = true;
        try
        {
            await _contactApi.DeleteContactAsync(chat.ChatId);

            if (ActiveChat?.ChatId == chat.ChatId)
                CloseChat();
            _allChats.Remove(chat);

            // Из папок тоже убираем — иначе вернувшийся чат «магически» окажется в старых папках.
            // Не через Any: он остановится на первой папке, а чат может лежать в нескольких
            var removedFromFolders = false;
            foreach (var folder in UserFolders)
                removedFromFolders |= folder.Model!.ChatIds.Remove(chat.ChatId);
            if (removedFromFolders)
                await SaveFoldersAsync();

            ApplyFilter();
            UpdateUnreadMarkers();
            ContactToDelete = null;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            ContactToDelete = null;
            ErrorMessage = "Сервер не нашёл этот чат или ещё не поддерживает удаление контактов (тогда сервер нужно обновить).";
        }
        catch (Exception ex)
        {
            ContactToDelete = null;
            ErrorMessage = $"Не удалось удалить контакт: {ex.Message}";
        }
        finally
        {
            IsDeletingContact = false;
        }
    }

    [RelayCommand]
    private void FindContact()
    {
        var shell = App.Services.GetService(typeof(ShellViewModel)) as ShellViewModel;
        shell?.OpenContactSearch();
    }
}
