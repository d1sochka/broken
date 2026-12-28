# Broken

Минималистичное Windows-приложение для обхода блокировок: объединяет **zapret-discord-youtube** (`winws2.exe`) и **TG-WS-PROXY** (`tg-ws-proxy-rs`) в одном окне.

### [⬇ Скачать установщик Broken-Setup.exe (Windows 10 / 11)](https://github.com/d1sochka/broken/releases/latest/download/Broken-Setup.exe)

Установит программу в `%LOCALAPPDATA%\Broken`, создаст ярлыки на Рабочем столе и в меню «Пуск», добавит удаление через «Программы и компоненты» и запустит **Broken**.

Нужен портативный вариант без установки? Скачайте [`Broken.exe`](dist/Broken.exe) ([Releases](https://github.com/d1sochka/broken/releases/latest)) и запустите. Все необходимые модули (`winws2` и `tg-ws-proxy`) скачаются и обновятся автоматически.

---

## Скриншоты

| Главная | Скорость | Настройки |
| :---: | :---: | :---: |
| <img src="docs/preview-home.png" width="260" alt="Главная"/> | <img src="docs/preview-speed.png" width="260" alt="Скорость"/> | <img src="docs/preview-settings.png" width="260" alt="Настройки"/> |

---

## Возможности

- **Главный экран**:
  - Анимированная 3D-кнопка включения/выключения в стиле ИИ.
  - Раздельное управление **TG-WS-PROXY** (Telegram без VPN) и **zapret-discord-youtube** (Discord, YouTube и др.).
  - Выбор стратегии (`general*.bat`) и быстрая проверка статуса подключения к Discord (**«Тест»**).
  - Подключение Telegram Desktop в один клик (**«Подключить»**).
- **Скорость**:
  - **Скорость сети** — замер загрузки, отдачи и пинга (10 секунд на фазу) со средним значением и графиком в реальном времени.
  - **Стратегии Zapret** — сканер всех стратегий `general*.bat` со статистикой и выделением самой быстрой.
- **Настройки**:
  - 4 плоские темы без градиентов: **Ночь OLED** (по умолчанию), **Тёмная**, **Графит**, **Светлая**.
  - Полный набор настроек Zapret (`Game Filter`, `IPSet Filter`, `YouTube WS`, `Replace Active Fakes`, `Update IPSet List`, `Update Hosts File`).
  - Автозапуск с Windows и сворачивание в системный трей с разными иконками для активного и неактивного состояния.
  - Автообновление репозиториев при запуске.

## Сборка из исходников (для разработчиков)

Если хотите собрать самостоятельно, достаточно встроенного в Windows `.NET Framework 4.8`:

```cmd
build.cmd
```

Готовый файл появится в `dist\Broken.exe`.

---

## Используемые проекты и благодарности

Приложение **Broken** работает на базе отличных проектов с открытым исходным кодом. Огромная благодарность их авторам и контрибьюторам:

- **[Flowseal/zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube)** — движок `winws2`, стратегии, списки доменов и скрипты обхода блокировок для Discord, YouTube и игр.
- **[Flowseal/tg-ws-proxy](https://github.com/Flowseal/tg-ws-proxy)** *(а также Rust-порт [valnesfjord/tg-ws-proxy-rs](https://github.com/valnesfjord/tg-ws-proxy-rs))* — локальный MTProto WebSocket-прокси для стабильной работы Telegram Desktop без VPN.

---

## Автор и поддержка

- **GitHub:** [d1sochka](https://github.com/d1sochka)
- **Угостить кофе:** [DonationAlerts](https://www.donationalerts.com/r/d1s0chka)

