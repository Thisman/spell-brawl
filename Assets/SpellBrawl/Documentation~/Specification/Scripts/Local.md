# Клиент, экраны и управление

[Спецификация Spell Brawl](../README.md)

## Вход и игровой цикл

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| UI-01 | ACCESS | На домашнем экране доступны ввод и генератор случайного имени на текущем языке, выбор одного из шести обликов, вращение модели, настройки, RU/EN, гардероб, быстрая игра, создание и вход по коду. При смене языка переводить стандартное имя «Магистр Бум» / Master Boom, сохраняя пользовательское имя. При наличии приглашения предложить вход. | HomeDocument LocalGame LocalRooms PlayerFields | RoomLayout.MainMenuFitsTheNarrowestLayout PointerClick.MainChangesSkinOnceForEachClick |
| UI-02 | ACCESS | В гардеробе три слота по четыре варианта. Сохранить код 0…63 отдельно от базового облика. Стрелки переключают слоты и варианты. Поворот модели не нажимает кнопку. Отмена отбрасывает изменения, открытие настроек сохраняет черновик. | LocalOutfit OutfitEditor LocalGame | Gameplay.CustomizationRoundTripsAllSixtyFourCodes SettingsUi.SettingsGearKeepsThePendingOutfitUntilSave |
| UI-03 | PLAY | При пустом имени запросить ввод. Быстрая игра открывает локальный FFA на arena с одним человеком и девятью ботами без сетевой комнаты. Сохранять введённое имя и облик между запусками. | LocalGame SoloSession PlayerFields | Scene.QuickPlayCanDraftAndReturnToMain |
| UI-04 | SOCIAL | Показывать состояние сервера и задержку либо маршрут Relay. В диалоге входа валидировать приглашение. После истечения места очистить сеанс и вернуть в меню с сообщением. Для Dedicated вне браузера доступна настройка адреса через F8. | LocalRooms HomeDocument LocalDialogs RoomClient | RoomClient.ExpiredSessionReturnsToMenuBeforeDisplayingServerError |
| UI-05 | SOCIAL | В лобби показать код, доступную ссылку, десять мест, заполнение ботами, команды, локального участника, быстрый обмен и выход. Гость видит ожидание вместо запуска. При смене команды сохранять остальные места. | LocalLobby RoomClient | TouchMenuLayout.LobbyFitsAllSeatsAndControls UnityServer.Teams |
| UI-06 | SOCIAL | Копировать код или ссылку по осознанному нажатию. При отказе браузера предоставить выделяемый текст. Поздний результат операции не должен менять уже закрытый диалог. | LocalClipboard LocalLobby WebClipboard | browser:WebClipboard |
| UI-07 | BUILD | В драфте показать текущие варианты с иллюстрациями и локализованным текстом. Клик, касание и цифры 1…3 выбирают соответствующую карту. После выбора игнорировать новые нажатия менее 0,165 с. | DraftDocument LocalGame Icons | ScreenDocument.CardButtonHasSeparateArtAndLocalizedFields |
| UI-08 | PLAY | На старте показать обратный отсчёт. Во время боя вывести HP и щит, способности и предметы, перезарядки, подсказки, число выживших или счёт сторон, убийства и время до сужения. | LocalHud LocalGame TouchHud | HudDocument.EquipmentAndTouchControlsUseTheSharedButtonPrefab |
| UI-09 | PLAY | Вне круга предупреждение о возврате приоритетнее строки статусов. Для боя выводить попадания, поглощение щитом, лечение и выбывания. Интерфейс вмещает полный состав противников. | LocalHud | HudDocument.AllOpponentsAndEliminationsFitWithoutCreatingMoreElements |
| UI-10 | PLAY | После собственной смерти дождаться конца настраиваемой анимации, затем переключиться на наблюдение или итоги. При нулевой длительности переключиться сразу. Клик или касание атаки меняет наблюдаемого живого мага. | LocalGame LocalControls LocalHud MageAnimationSettings | Death.BothDeathsKeepTheirModelsButOnlyLocalDeathDelaysSpectating Death.LastDeathFinishesBeforeResultsEvenWithoutAnotherSnapshot |
| UI-11 | PLAY | На итогах показать победителя или ничью, длительность, каждого мага, выбивания и здоровье. Сначала живые, затем по убыванию выбиваний и HP. Доступен выход в меню. В соло повтор открывает новый драфт, в сети хозяин возвращает комнату в лобби, гости ждут. | LocalResults LocalRooms LocalGame | ResultFlow.QuickPlayCanRestartAndThenLeaveUsingTheScoreboard TouchMenuLayout.ResultsKeepBothActionsClearOfScoresAndNavigation |

## Ввод и камера

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| UI-12 | ACCESS | На ПК WASD задают движение относительно камеры, пробел прыжок, ЛКМ Искру с повтором при удержании, Q/E/F обычные заклинания и R ульту. Клик по активной иконке выбирает слот, по пассивной не стреляет. | LocalControls GameInput LocalGame | GameInput.KeyboardTracksPressHoldAndReleaseAcrossUpdates LocalUi.SpellHotspotsFollowTheVisibleCombatBar |
| UI-13 | ACCESS | Стрелки и движение с ПКМ управляют камерой. V переключает режим захвата, C переориентирует камеру, колесо меняет масштаб в пределах 0,7…1,48. При свободном курсоре прицел следует за ним, при захвате фиксирован на экране. | LocalControls GameInput | review |
| UI-14 | ACCESS | На телефоне левый джойстик управляет обзором, правые стрелки движением. Допускать одновременные пальцы для обзора, движения, прыжка и атаки. Одиночное касание арены стреляет, свайп или отмена не стреляют. Удержание базовой кнопки повторяет выстрел. | TouchControls TouchHud LocalControls | TouchControls.AimingMovementSpellAndJumpHaveIndependentFingers TouchControls.TapAttacksOnceButSwipingHoldingAndCancellingDoNot |
| UI-15 | ACCESS | Не пропускать касание меню в бой, не передавать активное перетаскивание второму пальцу. При смене мыши и касаний на мобильном устройстве завершить текущее нажатие без подмены цели. | GameInput LocalControls TouchControls | GameInput.SecondTouchCannotStealAMenuDrag RoomLayout.SwitchingInputKeepsTheSameColorUnderTheTap |
| UI-16 | ACCESS | На телефоне и планшете требовать альбомную ориентацию. При блокировке экрана сбросить ввод, не останавливая локальные часы матча. На ПК при короткой стороне меньше 600 или длинной меньше 768 вывести просьбу увеличить окно. Для игры ширина должна быть больше высоты. Узкое окно ПК само по себе не включает сенсорный HUD. | LocalUi LocalGame LocalControls MenuArt OverlayDocument | MobileViewport.MobileRequiresLandscapeAtAnySize MobileViewport.NarrowDesktopWindowDoesNotEnablePhoneControls |
| UI-17 | ACCESS | Escape сначала закрывает настройки, затем при соответствующем состоянии диалог или гардероб, иначе переключает меню комнаты. На домашнем экране без окон ничего не делает. Потеря фокуса в бою открывает меню и отправляет нейтральный ввод. Меню не гарантирует паузу. | LocalGame LocalPanels OverlayDocument | SettingsUi.EscapeDoesNothingOnHomeAndClosesSettingsOpenedWithGear SettingsUi.EscapeCancelsCustomizationAndStaysOnHome |

## Представление, звук и настройки

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| UI-18 | ACCESS | Общие панели и префабы кнопок работают в меню, бою и просмотрщиках. Геометрия элементов и активных областей учитывает безопасную область, плотность и режим ввода. В мобильном лобби целевой размер кнопки минимум 48 единиц разметки с зазором 8. | DocumentView DocumentControls PrefabSlot ScreenLayers LocalUi MenuArt LocalPanels OverlayDocument | ScreenDocument.EveryButtonResolvesItsPrefabAndOwnsItsVisualTree RoomLayout.TouchMenuKeepsFortyEightPixelTargetsAndEightPixelGaps |
| UI-19 | ACCESS | Настройки сохраняют общую громкость, интерфейс и бой в диапазоне 0…100, отключение звука, чувствительность обзора и прокрутки 25…200 и инверсию Y. В драфте и бою вне настроек M переключает звук. | SettingsPanel LocalSettings GameSettings LocalGame | SettingsUi.SoundPageSavesAllThreeVolumesAndMute SettingsUi.ControlsSaveCameraScrollAndInversion |
| UI-20 | ACCESS | Применять громкость раздельно к двум источникам. Для кнопок различать нажатие и отпускание, включая последний фрагмент записи. Синтезированные игровые сигналы и записи кэшируются раздельно. | LocalAudio GameSettings | ButtonAudio.ButtonSpriteIncludesFinalRelease GameSettings.VolumeChangesApplyToBothExistingAudioSourcesIndependently |
| UI-21 | ACCESS | Выбор разрешения циклический, варианты native, 720, 900, 1080, 1440, 2160. ПК сохраняет пропорции, Web меняет холст, на мобильном устройстве ограничить короткую сторону 3D-рендера нативным размером без смещения UI. | GameSettings WebResolution LocalSettings | GameSettings.ResolutionPreservesTheWindowAspect GameSettings.MobileRenderingFitsTheShortEdgeAndNeverUpscales |
| UI-22 | ACCESS | Прокрутка настроек следует пальцу, колесо плавно доводит список до цели. Слайдер позволяет достичь обоих краёв. Возврат из настроек восстанавливает предыдущий экран. | SettingsPanel LocalSettings OverlayDocument | GameSettings.ScrollStepsEaseTowardTheirTargetAndDraggingTracksTheFinger SettingsUi.DraftSettingsReturnToTheMenuBeforeResuming |

## Смена сессии

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| UI-23 | SOCIAL | На запуске автоматически возобновить доступное место, если приглашение отсутствует или совпадает. Запоздалое восстановление из cookie не должно прерывать новую сессию либо открытый диалог. | LocalGame BrowserSession RoomClient | RoomClient.SessionScopeSeparatesInvitationsButIgnoresLanguageAndGallery |
| UI-24 | SOCIAL | До появления результатов запросить подтверждение выхода из комнаты, с экрана результатов выйти сразу. В одиночной игре вернуться домой. В сети продолжать опрос до подтверждения выхода и не отправлять повторно новую операцию. | LocalRooms OverlayDocument RoomClient | RoomClient.LeaveWaitsForOutstandingSyncAndRetriesTheSameOperation |
