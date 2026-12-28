# Комнаты, протокол и хранение

[Спецификация Spell Brawl](../README.md)

## Жизненный цикл

Создание → lobby → draft → countdown → play → results → lobby. Только первое создание назначает исходного хозяина. Участник комнаты, место и живой маг различны. Гость может временно потерять связь, оставаясь в составе. Явный выход и тайм-аут имеют разные последствия.

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| ROOM-01 | SOCIAL | Вход нового человека возможен только в лобби с числом мест меньше 10. Удалить неподходящие символы имени, нормализовать пробелы, обрезать до 16 кодовых точек и отклонить пустое. Ограничить skin диапазоном 0…5, некорректный outfit заменить на 0. | Room | UnityServer.Outfits |
| ROOM-02 | SOCIAL | Только хозяин меняет заполнение в lobby, запускает матч и возвращает results в lobby. Переданная в настройках карта должна быть arena. | Room ArenaApi | UnityServer.OnlyFreeForAllIsAccepted UnityServer.InvalidRequestsDoNotChangeCommittedRoom |
| ROOM-03 | SOCIAL | Доступен только режим «Каждый сам за себя». В create и settings допустимы отсутствие mode, пустая строка и ffa. Иное значение возвращает error.mode. Команда team возвращает error.command. Отказ не меняет комнату. Старые комнаты другого режима не восстанавливать. | Room ArenaApi Store | UnityServer.OnlyFreeForAllIsAccepted UnityServer.UnsupportedRoomModesAreNotRestored RelayArena.GuestCommandsAreExplicitlyLimited |
| ROOM-04 | SOCIAL | При fill=true дополнить состав до 10 ботами в момент старта. Без заполнения разрешить старт с 2…10 участниками. Для отказа оставить состав и фазу неизменными. | Room ArenaApi | UnityServer.TenPlayersCanStartWithoutBots UnityServer.InvalidRequestsDoNotChangeCommittedRoom Crossplay.TwoPlayersDraftCastAndFinishDuelOverUnityTransport |
| ROOM-05 | BUILD | Старт увеличивает номер раунда и открывает персональные тройки. Боты завершают выбор сразу. Человек выбирает предложенный ID с правильным номером шага строго до срока. Сервер закрывает каждый пропущенный срок первой картой и считает следующий от прошлого срока. | Room DraftRules | UnityServer.Draft UnityServer.DraftDeadlineRunsWithoutTrafficAndDoesNotRenewLease |
| ROOM-06 | SOCIAL | Когда все завершили выбор, создать общий матч на arena и начать отсчёт 3 с. После результатов возврат хозяином убирает ботов, выборы, снимок, таймеры боя и сигналы. Люди остаются в лобби. | Room | UnityServer.Draft Crossplay.TwoPlayersDraftCastAndFinishDuelOverUnityTransport |
| ROOM-07 | SOCIAL | При отсутствии связи 3 с место становится offline. В бою его ведёт бот. При возвращении участника вернуть ему управление и очистить старые команды. В активном лобби или итогах удалять отсутствующих 90 с. | Room Match | UnityServer.Session |
| ROOM-08 | SOCIAL | На Dedicated при исчезновении хозяина допустить перевыбор после 8 с с последнего контакта. При явном выходе удалить место сразу, в бою вывести мага и пересчитать победителя. При отсутствии людей удалить комнату. Для Relay действует NET-03. | Room ArenaApi | UnityServer.Session |
| ROOM-09 | SOCIAL | При бездействии более 120 с считать комнату истёкшей. Продвижение серверных часов само по себе не продлевает срок. При создании следующей комнаты очищать просроченные данные. | ArenaApi Store | UnityServer.Expiry |
| ROOM-10 | SOCIAL | Продвигать фазы и бой без опроса клиента. Использовать UTC как начальную отметку и монотонное время внутри запуска. После задержки выполнить максимум 60 шагов, применить свежий ввод лишь на последних трёх и сохранить дробный остаток времени. | UnityArenaServer Room ArenaApi | UnityServer.ClockRunsThirtyStepsWithoutPollingAndPersistsTheLastRevision |

## Контракт обмена

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| SRV-01 | OPS | DedicatedServer поднимает Unity Transport на 7777 и локальный HTTP на 4174 по умолчанию. Поддержаны -gamePort, -httpPort, -listenAll, -publicOrigin, -webRoot и -roomData. Нулевой HTTP-порт отключает WebHost. Оба транспорта обращаются к одному владельцу комнаты. Пределы реализации — 256 соединений, 180 сообщений в секунду на соединение и 128 параллельных HTTP-запросов. | DedicatedServer WebHost UnityRoomHost | review |
| SRV-02 | OPS | HTTP обслуживает страницу игры, разрешённые файлы клиента, /api, /metrics и /seat/. В карточке публичного приглашения оставить только валидный код и язык среди параметров игры. На русском и английском сообщить, что вход по ссылке автоматический. | WebHost Share | Sharing.CardsKeepOnlyValidatedRoomAndLanguage |
| SRV-03 | SOCIAL | Разбирать JSON по полю t. Команды ping, create, join, resume, sync, settings, direct, start, pick, lobby, leave, signal и metrics имеют отдельные обработчики. Обычный запрос ограничен 8192 символами, signal вне гостевого входа допускает до 65536. При ошибке ввода вернуть ошибку протокола, при отказе диска ответ retry. | Protocol ArenaApi UnityArenaServer | UnityServer.InvalidRequestsDoNotChangeCommittedRoom |
| SRV-04 | SOCIAL | Для изменения, которое может быть отвергнуто, работать с копией комнаты. Не вводить команды и не продвигать живой бой при отказе. Для повторной команды с тем же последним op участника, кроме входа и sync, не повторять эффект. | ArenaApi Room | UnityServer.RejectedCommandDoesNotAdvanceOrInjectActionsIntoTheLiveBattle |
| SRV-05 | SOCIAL | Для signal хранить адресата и номер, убирать прочитанные сообщения и записи старше 25 с. Гостевой вход Relay не предоставляет этот канал. | ArenaApi Room | UnityServer.Signals |
| SRV-06 | OPS | На Dedicated сохранять явные изменения лобби и выборы до подтверждения. Частые обновления объединять примерно за 0,5 с. Максимум четыре фоновые записи, одна на комнату. До удаления или синхронного сохранения дождаться предыдущей записи. При остановке сбросить очередь. | Store UnityArenaServer DedicatedServer | UnityServer.BackgroundSaveCannotOvertakeASynchronousCommandOrResurrectADeletedRoom |
| SRV-07 | OPS | Для каждого кода использовать JSON комнаты и предыдущую копию .bak. При повреждении последней версии восстанавливать целую. Один процесс на каталог. После сбоя последние ещё не записанные шаги могут потеряться. | Store | UnityServer.RestoreLastCompleteRoomIfLatestFileIsCorrupt |
| SRV-08 | OPS | Для выделенного веб-клиента операции save, load, clear изолированы по месту. Принимать только допустимый POST JSON с совпадающим источником. Локальная разработка ограничена loopback и портом сервиса. | SeatSession BrowserSession WebHost | SeatSession.SameOriginJsonPostOnly SeatSession.TwoPlayersInOneCookieJarCanReloadAndClearIndependently |

[Ограничения развёртывания и восстановления](../../Hosting.md) · [Формальная проверка старта](../Start.md).
