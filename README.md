# SOUNDPRO — Liquid Chrome Edition

Премиальное настольное аудио-приложение для Windows в стиле **Liquid Chrome + Black Glass + Experimental Minimalism** с **настоящей 3D-сценой (Three.js + React Three Fiber)**, **ShaderGradient**, **WebGL Liquid Glass**, **микшером громкости**, **Hard Bass**, **изменением голоса в реальном времени** и встроенным каталогом **MyInstants**.

---

## Что нового в v2.0.0 (Liquid Chrome Edition)

- **Полный редизайн Liquid Chrome + Black Glass**:
  - Строгая монохромная цветовая система (`#050505` / `#0B0B0B` / `#121212`, жидкое стекло, тонкие линии, чистая белая типографика).
  - Профессиональная типографическая пара: **Geist** (бренд и заголовки) + **Inter** (интерфейс и табличные цифровые значения).
- **Настоящая 3D-модель буквы `S` (Three.js + React Three Fiber)**:
  - Спроектирована по 3 симметричным C1-непрерывным кубическим кривым Безье (`ExtrudeGeometry` с 14-сегментными фасками).
  - Кастомная тёмная студийная HDRI-среда (`PMREMGenerator` + 5 студийных софтбоксов) для реалистичного полированного хрома (`metalness: 1.0`, `roughness: 0.16`, `clearcoat: 1.0`).
  - Сдержанный 3D-наклон, реакция на курсор и аудиосигнал.
- **ShaderGradient & WebGL Liquid Glass**:
  - Живой монохромный WebGL-фон (`Obsidian Chrome`, `Graphite Silk`, `Titanium Mist`) с реальным оптическим преломлением через стеклянные панели.
  - Режим **LITE MODE** в настройках для отключения тяжёлых WebGL-эффектов.
- **Обновлённый Soundboard**:
  - Режимы **Список / Сетка**, встроенная дорожка **Waveform**, живой поиск, категории (*Мемы*, *Музыка*, *Эффекты*), избранное `★`, сортировка, Drag & Drop аудиофайлов.
  - Эксклюзивное воспроизведение (новый звук автоматически останавливает предыдущий).
  - Быстрое назначение биндов клавиатуры в 1 клик + глобальные бинды (`Stop All`, `Hard Bass`).
- **Студийный аудиомикшер и DSP**:
  - Каналы **Master** (со стереометром **L / R**), **Soundboard**, **Microphone**, **Monitoring**, кнопки **MUTE** и 32-полосный **FFT-анализатор спектра**.
  - **3-полосный EQ** (`Bass`, `Mid`, `Treble`, `-12…+12 dB`).
  - **Hard Bass Booster**: пресеты *Light*, *Club*, *Hard Bass*, *Nuclear* + Low Shelf Boost (`+24 dB`), Sub Punch 58 Гц (`+18 dB`), Cutoff Hz и Drive.
  - **Voice Changer**: пресеты *Chipmunk*, *Demon*, *Robot*, *Radio*, *Cave*, *Anonymous* + Ring Mod, Radio Bandpass, Echo и Distortion.
- **Встроенный MyInstants**:
  - Прямой импорт звуков по ссылке с `myinstants.com`, поиск, **Тренды RU**, прослушка и сохранение прямо в Soundboard (встроенный прокси внутри `SoundPro.exe`).
- **Нативное Windows-приложение (`SoundPro.exe`)**:
  - Тёмный заголовок окна Windows, встроенный WebView2-хост и многоразмерная монохромная 3D-иконка `SoundPro.ico`.

---

## Быстрый запуск

1. Скачай **`SoundPro-v2.0.0-Windows-x64.zip`** из раздела [Releases](https://github.com/ArmenSwerMOnta/SoundPro/releases/latest).
2. Распакуй архив и запусти **`SoundPro.exe`**.

---

## Участники (Contributors)

- **[@ArmenSwerMOnta](https://github.com/ArmenSwerMOnta)** — автор проекта, арт-дирекшн, тестирование и публикация.
- **[@Werfy-ser](https://github.com/Werfy-ser)** — соавтор и контрибьютор.
- **Antigravity (Google DeepMind)** — соавтор и разработка (3D-сцена, WebGL Liquid Glass, аудиодвижок, микшер, Hard Bass, Voice Changer, MyInstants и Windows-хост).
