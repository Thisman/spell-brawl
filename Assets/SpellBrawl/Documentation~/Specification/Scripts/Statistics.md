# Аналитика и данные раунда

[Спецификация Spell Brawl](../README.md)

Игрок получает экран итогов, разработчик получает агрегаты. Источники данных разделены. Файл состояния комнаты может содержать имя и состав, статистический отчёт имеет ограниченный словарь полей.

| ID | Цель | Условие и ожидаемый результат | Реализация | Проверка |
|---|---|---|---|---|
| STAT-01 | OPS | При смене предложения зарегистрировать тройку один раз. Для выбора сохранить шаг, ID карты, варианты и время не больше 20 с. Различать вход в лобби, возврат к месту, старт матча, PvP, досрочный выход, результат и победу. | RoundMetrics LocalStatistics | Metrics.DraftMeasuresOffersOnceAndCapsEachChoiceAtTwentySeconds |
| STAT-02 | OPS | Считать только подтверждённые события до решающего шага включительно. Последующие 3 с по SIM-17 исключить из отчёта. Учитывать время боя и жизни, время снаружи, место, убийства, смерти, входящий урон, лаву, лечение, прыжки, толчки и по навыкам применения, попадания и фактически снятые HP. Повторный кадр не удваивает попадание. Для режима передавать только ffa. Место при выбывании равно числу оставшихся в живых плюс один. Победитель получает первое место, при ничьей место равно нулю. | RoundMetrics LocalStatistics | Metrics.ReloadDoesNotDoubleCountConfirmedHitsOrIncludePredictedHits Metrics.AcceptFinalResultBeforeOrAfterRoomNotice Metrics.BasicShotsUseAppliedDamageAndIgnorePassiveAndCosmeticEvents |
| STAT-03 | OPS | Хранить ограниченные выборки FPS и сети, включая p95, разброс и долю быстрой передачи. Не подмешивать сетевые значения в соло. Сохранять промежуточную статистику незаконченной сетевой сессии, отбрасывать повреждённые записи и записи другого режима. | RoundMetrics BrowserSession | Metrics.MetricsHaveBoundedSamplesAndRejectBrokenResumeData Metrics.EliminatedMageKeepsPlaceAndSoloFpsExcludesNetwork |
| STAT-04 | OPS | Согласовать окончание по кадру и уведомлению комнаты в любом порядке. В отчёте Метрики отдельно обрабатывать ранний выход. Итог и доли побед отправлять однократно, длинные отчёты разбивать по картам. | LocalStatistics MetricaReport RoundMetrics | Metrics.AcceptFinalResultBeforeOrAfterRoomNotice MetricaReport.EndSendsBattleAndWinRatesOnce MetricaReport.EarlyExitReportsOnlyTheCurrentStage |
| STAT-05 | OPS | В WebGL при активной Метрике отправлять цели через JS. Использовать канонический адрес без приглашения. При отсутствии интеграции и маршруте Dedicated отправлять JSON на /metrics. На Relay без интеграции не переходить к HTTP. Установленные клиенты не выполняют эту ветку отправки. | LocalStatistics Metrica MetricaReport | browser:Metrica MetricaReport.PicksAndRoundStartUseCatalogueNamesAndSplitLongReports |
| STAT-06 | OPS | Сервер принимает только разрешённые цели, числовые поля, метки и известные карты. Если передано поле mode, его значение должно быть ffa. Не сохранять в статистике имена и ключи. Для offers и picks допускать до 21 ID, для skills до 43 записей. Сохранять по UTC в суточном JSONL без автоматической ротации старых файлов. | Statistics Store ArenaApi | UnityServer.Metrics |

[Хранение на сервере](../../Hosting.md) · [Интеграция Метрики и публикация](../../Development.md).
