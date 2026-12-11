namespace SoldatWatch.Services;

/// <summary>
/// Локализация интерфейса: English / Русский / Français / Polski.
/// L.T("key") возвращает строку текущего языка; отсутствие перевода — английский.
/// </summary>
public static class L
{
    public static readonly (string Id, string Title)[] Languages =
    {
        ("en", "English"),
        ("ru", "Русский"),
        ("fr", "Français"),
        ("pl", "Polski"),
    };

    public static string Current
    {
        get
        {
            var lang = ConfigStore.Instance.Language;
            return Languages.Any(l => l.Id == lang) ? lang : "en";
        }
    }

    public static string T(string key)
    {
        var lang = Current;
        if (Tables.TryGetValue(lang, out var table) && table.TryGetValue(key, out var value))
            return value;
        return Tables["en"].TryGetValue(key, out var en) ? en : key;
    }

    /// <summary>Форматированная строка текущего языка.</summary>
    public static string F(string key, params object[] args) => string.Format(T(key), args);

    private static readonly Dictionary<string, Dictionary<string, string>> Tables = new()
    {
        ["en"] = new()
        {
            ["tray_toggle"] = "Show / Hide (right Ctrl + arrow)",
            ["tray_sound"] = "🔔 Sound: players appeared (Soldat 2)",
            ["tray_autostart"] = "🚀 Start with Windows",
            ["tray_start_hidden"] = "🙈 Start hidden in tray",
            ["tray_toasts"] = "🔔 Windows notifications",
            ["tray_language"] = "Language / Язык",
            ["tray_theme"] = "Theme",
            ["tray_size"] = "Window size",
            ["size_s"] = "Small",
            ["size_m"] = "Medium",
            ["size_l"] = "Large",
            ["accent_pick"] = "🎨 Button color…",
            ["accent_reset"] = "✕ Reset custom button color",
            ["tray_admin_badge"] = "Running as administrator ✓",
            ["tray_restart_admin"] = "Restart as administrator",
            ["tray_exit"] = "Exit",
            ["hide_tooltip"] = "Hide (right Ctrl + arrow)",

            ["soldat_header"] = "🎮 Soldat 2 — who's playing",
            ["pubs"] = "Public servers",
            ["queued"] = "Queued",
            ["ranked"] = "Ranked",
            ["updated"] = "updated",
            ["loading"] = "Loading…",
            ["sound_chip"] = "🔔 Sound when someone appears",
            ["sound_on_hint"] = "Sound will play when someone appears",
            ["sound_off_hint"] = "Sound is off — enable the toggle above",
            ["refresh_tooltip"] = "Refresh now",
            ["data_error"] = "Failed to get data: ",
            ["nobody_title"] = "Nobody is playing right now",
            ["toast_title"] = "🎮 Players appeared in Soldat 2",
            ["toast_body"] = "There are now {0} players in public servers (+{1}). Time to join!",
            ["ranked_tag"] = "ranked",
        },

        ["ru"] = new()
        {
            ["tray_toggle"] = "Показать / Скрыть (правый Ctrl + стрелка)",
            ["tray_sound"] = "🔔 Звук: игрок появился (Soldat 2)",
            ["tray_autostart"] = "🚀 Автозапуск с Windows",
            ["tray_start_hidden"] = "🙈 Запускать скрытым",
            ["tray_toasts"] = "🔔 Windows-уведомления",
            ["tray_language"] = "Language / Язык",
            ["tray_theme"] = "Тема",
            ["tray_size"] = "Размер окна",
            ["size_s"] = "Маленькое",
            ["size_m"] = "Среднее",
            ["size_l"] = "Большое",
            ["accent_pick"] = "🎨 Цвет кнопок…",
            ["accent_reset"] = "✕ Сбросить свой цвет кнопок",
            ["tray_admin_badge"] = "Запущен от администратора ✓",
            ["tray_restart_admin"] = "Перезапустить от администратора",
            ["tray_exit"] = "Выход",
            ["hide_tooltip"] = "Скрыть (правый Ctrl + стрелка)",

            ["soldat_header"] = "🎮 Soldat 2 — кто играет",
            ["pubs"] = "В пабах",
            ["queued"] = "В очередях",
            ["ranked"] = "На ранкед",
            ["updated"] = "обновлено",
            ["loading"] = "Загружаю…",
            ["sound_chip"] = "🔔 Звук, когда кто-то появился",
            ["sound_on_hint"] = "Звук включится, когда кто-то появится",
            ["sound_off_hint"] = "Звук выключен — включите тумблер выше",
            ["refresh_tooltip"] = "Обновить сейчас",
            ["data_error"] = "Не удалось получить данные: ",
            ["nobody_title"] = "Сейчас никого нет",
            ["toast_title"] = "🎮 В Soldat 2 появились игроки",
            ["toast_body"] = "В пабах сейчас {0} (+{1}). Пора заходить!",
            ["ranked_tag"] = "ранкед",
        },

        ["fr"] = new()
        {
            ["tray_toggle"] = "Afficher / Masquer (Ctrl droit + flèche)",
            ["tray_sound"] = "🔔 Son : des joueurs sont arrivés (Soldat 2)",
            ["tray_autostart"] = "🚀 Démarrer avec Windows",
            ["tray_start_hidden"] = "🙈 Démarrer masqué",
            ["tray_toasts"] = "🔔 Notifications Windows",
            ["tray_language"] = "Language / Язык",
            ["tray_theme"] = "Thème",
            ["tray_size"] = "Taille de la fenêtre",
            ["size_s"] = "Petite",
            ["size_m"] = "Moyenne",
            ["size_l"] = "Grande",
            ["accent_pick"] = "🎨 Couleur des boutons…",
            ["accent_reset"] = "✕ Réinitialiser la couleur des boutons",
            ["tray_admin_badge"] = "Exécution en tant qu'administrateur ✓",
            ["tray_restart_admin"] = "Redémarrer en administrateur",
            ["tray_exit"] = "Quitter",
            ["hide_tooltip"] = "Masquer (Ctrl droit + flèche)",

            ["soldat_header"] = "🎮 Soldat 2 — qui joue",
            ["pubs"] = "Serveurs publics",
            ["queued"] = "En file d'attente",
            ["ranked"] = "Classés",
            ["updated"] = "mis à jour",
            ["loading"] = "Chargement…",
            ["sound_chip"] = "🔔 Son quand quelqu'un apparaît",
            ["sound_on_hint"] = "Le son se déclenchera quand quelqu'un apparaîtra",
            ["sound_off_hint"] = "Son désactivé — activez le bouton ci-dessus",
            ["refresh_tooltip"] = "Actualiser maintenant",
            ["data_error"] = "Échec de récupération des données : ",
            ["nobody_title"] = "Personne ne joue actuellement",
            ["toast_title"] = "🎮 Des joueurs sont arrivés dans Soldat 2",
            ["toast_body"] = "Il y a maintenant {0} joueurs sur les serveurs publics (+{1}). À vous de jouer !",
            ["ranked_tag"] = "classé",
        },

        ["pl"] = new()
        {
            ["tray_toggle"] = "Pokaż / ukryj (prawy Ctrl + strzałka)",
            ["tray_sound"] = "🔔 Dźwięk: pojawili się gracze (Soldat 2)",
            ["tray_autostart"] = "🚀 Autostart z Windows",
            ["tray_start_hidden"] = "🙈 Uruchamiaj ukryty",
            ["tray_toasts"] = "🔔 Powiadomienia Windows",
            ["tray_language"] = "Language / Язык",
            ["tray_theme"] = "Motyw",
            ["tray_size"] = "Rozmiar okna",
            ["size_s"] = "Małe",
            ["size_m"] = "Średnie",
            ["size_l"] = "Duże",
            ["accent_pick"] = "🎨 Kolor przycisków…",
            ["accent_reset"] = "✕ Przywróć własny kolor przycisków",
            ["tray_admin_badge"] = "Uruchomiono jako administrator ✓",
            ["tray_restart_admin"] = "Uruchom ponownie jako administrator",
            ["tray_exit"] = "Wyjście",
            ["hide_tooltip"] = "Ukryj (prawy Ctrl + strzałka)",

            ["soldat_header"] = "🎮 Soldat 2 — kto gra",
            ["pubs"] = "Serwery publiczne",
            ["queued"] = "W kolejce",
            ["ranked"] = "Ranked",
            ["updated"] = "zaktualizowano",
            ["loading"] = "Ładowanie…",
            ["sound_chip"] = "🔔 Dźwięk, gdy ktoś się pojawi",
            ["sound_on_hint"] = "Dźwięk włączy się, gdy ktoś się pojawi",
            ["sound_off_hint"] = "Dźwięk wyłączony — włącz przełącznik wyżej",
            ["refresh_tooltip"] = "Odśwież teraz",
            ["data_error"] = "Nie udało się pobrać danych: ",
            ["nobody_title"] = "Teraz nikogo nie ma",
            ["toast_title"] = "🎮 W Soldat 2 pojawili się gracze",
            ["toast_body"] = "Na serwerach publicznych jest teraz {0} graczy (+{1}). Czas dołączyć!",
            ["ranked_tag"] = "ranked",
        },
    };
}
