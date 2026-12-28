# Как разместить Spell Brawl на Linux

Для itch.io используйте отдельный архив `Spell-Brawl-Itch.zip` из меню **Spell Brawl → Build → Pack itch.io**. Загрузите ZIP как игру HTML с запуском в браузере. Хост ведёт бой в своей вкладке, а гости подключаются по коду через Unity Relay. Комната живёт до выхода хоста. На своём статическом сайте можно включить ту же схему параметром `?network=relay`.

Далее описана установка выделенного сервера из `Spell-Brawl-Web.zip`.

Для сетевой игры нужны обе папки из архива. В `Web/` лежит браузерная сборка Unity. Процесс из `Server/` раздаёт её, ведёт комнаты и рассчитывает бои. На том же компьютере nginx принимает HTTPS и защищённые WebSocket-соединения. Unity Editor, отдельный .NET SDK и база данных для запуска не нужны.

В примерах игра открывается по адресу `https://play.example.org/`. Замените домен на свой во всех командах и конфигурациях. Выделите для игры корень домена или поддомена. Клиент обращается к `/ws`, `/api`, `/metrics` и `/seat/…` от корня сайта.

| Запрос браузера | Куда направляет nginx |
| --- | --- |
| `https://play.example.org/`, `/Build/…`, ссылки с `?room=…` | `http://127.0.0.1:4174` |
| `POST /api`, `POST /metrics`, `POST /seat/…` | Тот же HTTP-сервер на порту 4174 |
| `wss://play.example.org/ws` | Unity Transport по WebSocket на `127.0.0.1:7777/ws` |

Для восстановления игрока после перезагрузки клиент использует Unity PlayerPrefs. Запасная копия идентификатора комнаты и ключа игрока хранится в краткосрочной cookie с ограниченным путём. Для каждой ссылки-приглашения и параметра `seat` используется отдельный путь. Прокси должен передавать `Cookie` и `Set-Cookie` для `/seat/…`. Не записывайте тела запросов и cookie в журнал. Через WebSocket эти cookie не отправляются.

## 1. Подготовьте сервер

Подойдёт Linux x86-64 с glibc. В примере используются Ubuntu или Debian, systemd и nginx. Направьте DNS-запись домена на этот компьютер и подготовьте действующий TLS-сертификат с полной цепочкой. Откройте для игры TCP 443 и TCP 80 для перенаправления на HTTPS. Оставьте 4174 и 7777 закрытыми для внешних подключений. UDP в этой конфигурации не нужен.

Распакуйте архив в `/srv/spell-brawl`. В этом каталоге должны находиться `Hosting.md`, `Licenses/`, `Web/` и `Server/`. Сохраните рядом с `Server/SpellBrawl.x86_64` файл `UnityPlayer.so`, остальные библиотеки и всю папку `SpellBrawl_Data/`.

Выполните из корня распакованного архива. Первую команду создания пользователя можно пропустить, если учётная запись и группа `spellbrawl` уже существуют.

```bash
cd /srv/spell-brawl
sudo useradd --system --user-group --home-dir /var/lib/spellbrawl --shell /usr/sbin/nologin spellbrawl
sudo install -d -o spellbrawl -g spellbrawl -m 0700 /var/lib/spellbrawl
sudo chmod 0755 ./Server/SpellBrawl.x86_64
sudo -u spellbrawl test -x ./Server/SpellBrawl.x86_64
sudo -u spellbrawl test -r ./Server/UnityPlayer.so
sudo -u spellbrawl test -r ./Web/index.html
```

Проверки `test` при успехе ничего не выводят. Сервису нужны чтение файлов сборки и доступ к их каталогам. Данные записываются отдельно в `/var/lib/spellbrawl`.

## 2. Проверьте запуск вручную

```bash
cd /srv/spell-brawl
sudo -H -u spellbrawl ./Server/SpellBrawl.x86_64 \
  -batchmode -nographics -logFile - \
  -webRoot "$PWD/Web" -roomData /var/lib/spellbrawl \
  -publicOrigin https://play.example.org \
  -httpPort 4174 -gamePort 7777
```

Дождитесь `Spell Brawl server ready`. Флаг `-logFile -` выводит [журнал Unity](https://docs.unity3d.com/6000.0/Documentation/Manual/PlayerCommandLineArguments.html) в консоль. Во втором терминале проверьте, что процесс отдаёт страницу и отвечает на команды.

```bash
curl -fsSI http://127.0.0.1:4174/
curl -fsS http://127.0.0.1:4174/api -H 'Content-Type: application/json' --data '{"t":"ping"}'
ss -ltn | grep -E ':(4174|7777)[[:space:]]'
```

Ожидаются HTTP 200, ответ `{"online":true}` и два локальных TCP-порта. Перед запуском службы остановите ручной экземпляр сочетанием Ctrl+C.

| Ключ | Назначение |
| --- | --- |
| `-webRoot` | Путь к папке с `index.html`. По умолчанию сервер ищет рядом с `Server/` папку `Web/`. |
| `-roomData` | Постоянный каталог комнат и статистики. По умолчанию используется `Application.persistentDataPath/SpellBrawlServer` для пользователя процесса. |
| `-publicOrigin` | Публичный адрес с протоколом и доменом для превью приглашений. Укажите его без пути и параметров. |
| `-httpPort` | По умолчанию 4174. Значение 0 отключает раздачу сайта, резервный HTTP API и приём статистики по HTTP. |
| `-gamePort` | Внутренний TCP-порт Unity Transport. По умолчанию 7777. При изменении исправьте также `proxy_pass` для `/ws`. |
| `-listenAll` | Разрешает Unity Transport слушать все IPv4-интерфейсы. При nginx на том же компьютере опустите этот флаг. Внутренний WebSocket работает без TLS. |

## 3. Настройте автозапуск

Сохраните файл `/etc/systemd/system/spellbrawl.service`. Для новой версии игры сохраняйте тот же каталог данных.

```ini
[Unit]
Description=Spell Brawl Unity Dedicated Server
After=network.target

[Service]
Type=simple
User=spellbrawl
Group=spellbrawl
WorkingDirectory=/srv/spell-brawl
ExecStart=/srv/spell-brawl/Server/SpellBrawl.x86_64 -batchmode -nographics -logFile - -webRoot /srv/spell-brawl/Web -roomData /var/lib/spellbrawl -publicOrigin https://play.example.org -httpPort 4174 -gamePort 7777
Restart=on-failure
RestartSec=3
UMask=0077
NoNewPrivileges=true

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now spellbrawl.service
sudo systemctl status spellbrawl.service --no-pager
sudo journalctl -u spellbrawl.service -n 40 --no-pager
```

## 4. Настройте nginx

Поместите пример в `/etc/nginx/conf.d/spellbrawl.conf`, подключаемый внутри блока `http`. Укажите свой домен и пути к [сертификату и закрытому ключу](https://nginx.org/ru/docs/http/configuring_https_servers.html). Храните ключ вне архива и веб-каталога. Доступ к нему нужен nginx.

```nginx
map $http_origin $spellbrawl_ws_allowed {
    default                    0;
    "https://play.example.org" 1;
    ""                         1;
}

server {
    listen 80;
    server_name play.example.org;
    return 308 https://play.example.org$request_uri;
}

server {
    listen 443 ssl;
    server_name play.example.org;
    ssl_certificate     /etc/letsencrypt/live/play.example.org/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/play.example.org/privkey.pem;
    ssl_protocols TLSv1.2 TLSv1.3;
    client_max_body_size 64k;

    location = /ws {
        if ($spellbrawl_ws_allowed = 0) { return 403; }
        proxy_pass http://127.0.0.1:7777;
        proxy_http_version 1.1;
        proxy_set_header Host $proxy_host;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_set_header Cookie "";
        proxy_set_header Authorization "";
        proxy_read_timeout 300s;
        proxy_send_timeout 300s;
        proxy_buffering off;
    }

    location / {
        proxy_pass http://127.0.0.1:4174;
        proxy_http_version 1.1;
        proxy_set_header Host $proxy_host;
        proxy_set_header Connection "";
        proxy_cache off;
    }
}
```

- Путь [WebSocket](https://nginx.org/ru/docs/http/websocket.html) должен остаться ровно `/ws`. В `proxy_pass` после порта нет завершающего слеша. Браузер передаёт `Origin` сайта, клиент Unity может подключаться без этого заголовка.
- Для HTTP оставьте [заголовок Host](https://nginx.org/ru/docs/http/ngx_http_proxy_module.html#proxy_set_header) равным `$proxy_host`. Встроенный HTTP-сервер принимает адрес `127.0.0.1:4174`. Внешние ссылки в HTML он формирует по `-publicOrigin`.
- Если в DNS есть запись AAAA, настройте также IPv6 на nginx и в сетевом экране. Добавьте `listen [::]:80;` и `listen [::]:443 ssl;` в соответствующие блоки.
- Сборка содержит обычные файлы `.wasm`, `.js` и `.data`. Встроенный сервер сам выставляет MIME-типы. Не задавайте принудительно `Content-Encoding: br` или `gzip` для этих файлов.

```bash
sudo nginx -t && sudo systemctl reload nginx
curl -fsSI https://play.example.org/Build/Web.wasm
curl -fsS https://play.example.org/api -H 'Content-Type: application/json' --data '{"t":"ping"}'
```

Для `Web.wasm` ожидаются HTTP 200 и `Content-Type: application/wasm`. Для `/api` ожидается `{"online":true}`.

## 5. Проверьте сетевой бой

1. Откройте `https://play.example.org/` и создайте комнату. В инструментах разработчика откройте «Сеть» → «WS». Для `wss://play.example.org/ws` должен появиться статус **101 Switching Protocols** и обмен двоичными сообщениями.
2. Откройте приглашение во втором профиле браузера или на другом устройстве. Убедитесь, что гость попал в лобби без нажатий. Начните бой и выберите семь карт с обеих сторон.
3. Проверьте перемещение и применение заклинаний у обоих игроков. Перезагрузите страницу одного участника, сохранив тот же адрес и профиль браузера. Клиент должен вернуться в активную комнату.

Если комната работает, но в браузере видны только запросы `POST /api`, клиент мог перейти на резервный HTTP-канал. Проверьте путь `/ws`, домен в `map`, заголовки переключения протокола и порт 7777. Успешная быстрая игра с ботами проверяет только локальный режим. При HTTP 502 сначала проверьте службу и оба локальных порта.

## Хранение данных и ограничения

- Запускайте **один процесс** на каталог данных. В памяти процесса находятся активные комнаты. HTTP и WebSocket должны вести к одному экземпляру сервера.
- В `/var/lib/spellbrawl/rooms/` хранятся файлы `КОД.json` и предыдущие версии `КОД.json.bak`. В них есть имена, состав, выбор карт и состояние боя. При старте сервер пытается восстановить последнюю целую версию. Изменения лобби и выбор карт сохраняются сразу. Во время боя сервер объединяет частые обновления и записывает их примерно раз в полсекунды. После сбоя могут потеряться последние действия.
- Комната истекает после 120 секунд без обновлений. Просроченные файлы удаляются при создании следующей комнаты. Резервная копия файла не продлевает сессию.
- Статистика записывается в `stats-ГГГГ-ММ-ДД.jsonl` по UTC. Автоматической очистки этих файлов нет. Контролируйте место на диске и задайте срок хранения статистики и журналов.
- Код комнаты можно передавать друзьям. Ключ возврата игрока хранится в [Unity PlayerPrefs](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/PlayerPrefs.html) без шифрования. Не публикуйте данные браузера, содержимое сетевых сообщений, каталог комнат и резервные копии. Для запуска сервера общий API-ключ не требуется.
- В одной комнате до 10 игроков. Сервер допускает до 256 одновременных соединений Unity Transport, до 180 сообщений в секунду на соединение и до 128 одновременно обрабатываемых HTTP-запросов. Это программные пределы. Реальную вместимость проверьте под нагрузкой на выбранной машине.
- При обновлении дождитесь завершения активных боёв, остановите службу, сделайте копию каталога данных, замените `Web/` и `Server/` вместе и запустите службу. Повторите проверку HTTPS и сетевого боя.
