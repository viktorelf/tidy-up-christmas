# 🎄 Tidy Up! Christmas Shop

> A cozy Christmas organizing game — a little shop, a little mess, and a lot of holiday magic.

![Status](https://img.shields.io/badge/status-pre--production-C5A16B)
![Engine](https://img.shields.io/badge/engine-Unity-333333)
![Language](https://img.shields.io/badge/language-C%23-512BD4)
![Platform](https://img.shields.io/badge/platform-Windows-3975B8)
![Mode](https://img.shields.io/badge/mode-singleplayer-426B50)

**[English](#english) · [Українська](#ukrainian)**

---

<a id="english"></a>
## 🇬🇧 English

### About the game

**Tidy Up! Christmas Shop** is a first-person, single-player cozy organizing game set in a small Christmas shop preparing for the holiday season.

Explore the shop, collect misplaced items, unpack boxes and arrange festive merchandise on shelves. As each department is completed, the shop gradually comes to life with warm lights, Christmas decorations and relaxing sounds.

There are no timers, enemies, customers or economic management systems. The experience focuses on atmosphere, intuitive interaction and the satisfaction of restoring order.

### Planned features

- A compact Christmas shop with a possible mezzanine floor.
- First-person exploration and intuitive object interaction.
- Item collection, sorting and shelf organization.
- Snap-based placement with lightweight physics.
- Festive merchandise: ornaments, gifts, toys, candles, tableware and textiles.
- Department-based progress and visual rewards.
- Cozy lighting, snowfall outside the windows and ambient audio.
- Local save system and configurable controls, audio and graphics.

### Technology stack

| Technology | Purpose |
| --- | --- |
| Unity 6 LTS | Game engine |
| C# | Gameplay programming |
| Universal Render Pipeline (URP) | Rendering and lighting |
| Unity Input System | Player controls |
| ScriptableObjects | Data-driven item definitions |
| Prefabs | Reusable objects and environment components |
| Blender | 3D modeling and asset preparation |
| Git & GitHub | Version control and collaboration |
| Git LFS | Large binary assets, where needed |
| Steamworks | Planned distribution integration |

### Proposed architecture

The project will use a modular, data-driven architecture. Gameplay logic should be separated from item definitions and visual assets, allowing new merchandise and departments to be added without rewriting the core interaction system.

```mermaid
flowchart TD
    P[Player Controller] --> I[Interaction System]
    I --> H[Item Handling]
    H --> S[Placement System]
    D[Item Definitions] --> H
    D --> S
    S --> R[Department Progress]
    R --> G[Game Progress]
    G --> U[UI]
    G --> V[Visual Rewards]
    G --> W[Save System]
    S --> A[Audio Feedback]
```

| Module | Responsibility |
| --- | --- |
| Player | Movement, camera and input |
| Interaction | Raycast-based object detection and interaction |
| Items | Item definitions, categories and runtime state |
| Placement | Slot validation, snapping and occupancy |
| Progress | Department completion and overall game state |
| Audio | Interaction sounds, ambience and music |
| UI | Prompts, progress indicators and menus |
| Save | Local persistence using stable item and slot identifiers |

### Proposed project structure

```text
tidy-up-christmas/
├── Assets/
│   └── _Game/
│       ├── Art/
│       │   ├── Models/
│       │   ├── Materials/
│       │   └── Textures/
│       ├── Audio/
│       ├── Data/
│       ├── Prefabs/
│       ├── Scenes/
│       ├── Scripts/
│       │   ├── Player/
│       │   ├── Interaction/
│       │   ├── Items/
│       │   ├── Placement/
│       │   ├── Progress/
│       │   ├── Audio/
│       │   ├── Save/
│       │   └── UI/
│       └── UI/
├── Packages/
├── ProjectSettings/
├── .gitignore
├── .gitattributes
└── README.md
```

### Development roadmap

- [x] Create the GitHub repository.
- [ ] Configure the shared Unity project and version control.
- [ ] Build a greybox prototype with first-person controls.
- [ ] Implement item pickup, placement and progress tracking.
- [ ] Create a polished vertical slice: one shelf and ten items.
- [ ] Build the shop environment and festive merchandise.
- [ ] Add audio, lighting, menus and local saves.
- [ ] Test, optimize and prepare a Windows build.
- [ ] Prepare the Steam store page and release materials.

### Collaboration

Use the same Unity Editor version on both computers. Pull the latest changes before starting work, create feature branches for substantial changes, and use pull requests to integrate them into `main`.

Commit Unity `.meta` files alongside their assets. Do not commit generated directories such as `Library/`, `Temp/` or `Logs/`. Avoid editing the same scene or prefab simultaneously. Configure Git LFS before adding large binary assets, if required.

---

<a id="ukrainian"></a>
## 🇺🇦 Українська

### Про гру

**Tidy Up! Christmas Shop** — затишна однокористувацька гра від першої особи, присвячена впорядкуванню невеликої різдвяної крамниці напередодні свят.

Гравець досліджує приміщення, збирає розкидані предмети, розпаковує коробки та розставляє святкові товари на полицях. Після завершення кожного відділу крамниця поступово оживає завдяки теплому освітленню, різдвяним прикрасам і приємному звуковому супроводу.

У грі немає таймерів, ворогів, покупців чи економічного менеджменту. Основна увага приділяється атмосфері, інтуїтивній взаємодії та задоволенню від наведення ладу.

### Заплановані можливості

- Компактна різдвяна крамниця з можливим антресольним поверхом.
- Пересування та взаємодія з предметами від першої особи.
- Збирання, сортування та розміщення товарів на полицях.
- Автоматичне прив'язування предметів до визначених позицій зі спрощеною фізикою.
- Святкові товари: прикраси, подарунки, іграшки, свічки, посуд і текстиль.
- Відстеження прогресу відділів та візуальні винагороди.
- Затишне освітлення, сніг за вікнами й атмосферний звук.
- Локальне збереження прогресу та налаштування керування, звуку й графіки.

### Технологічний стек

| Технологія | Призначення |
| --- | --- |
| Unity 6 LTS | Ігровий рушій |
| C# | Програмування ігрової логіки |
| Universal Render Pipeline (URP) | Рендеринг та освітлення |
| Unity Input System | Керування гравцем |
| ScriptableObjects | Опис ігрових предметів на основі даних |
| Prefabs | Повторно використовувані об'єкти та компоненти оточення |
| Blender | Створення та підготовка 3D-моделей |
| Git & GitHub | Контроль версій і спільна розробка |
| Git LFS | Зберігання великих бінарних файлів за потреби |
| Steamworks | Запланована інтеграція для поширення гри |

### Попередня архітектура

Передбачається модульна архітектура з відокремленням ігрової логіки від описів предметів та графічних ресурсів. Це дозволить додавати нові товари й відділи без переписування основної системи взаємодії.

```mermaid
flowchart TD
    P[Керування гравцем] --> I[Система взаємодії]
    I --> H[Робота з предметами]
    H --> S[Система розміщення]
    D[Дані предметів] --> H
    D --> S
    S --> R[Прогрес відділів]
    R --> G[Загальний прогрес]
    G --> U[Інтерфейс]
    G --> V[Візуальні винагороди]
    G --> W[Збереження]
    S --> A[Звуковий супровід]
```

| Модуль | Відповідальність |
| --- | --- |
| Player | Пересування, камера та керування |
| Interaction | Виявлення об'єктів через Raycast та взаємодія |
| Items | Описи, категорії та поточний стан предметів |
| Placement | Перевірка відповідності, прив'язування та зайнятість позицій |
| Progress | Завершення відділів і загальний стан гри |
| Audio | Звуки взаємодії, музика та атмосфера |
| UI | Підказки, індикатори прогресу та меню |
| Save | Локальне збереження за стабільними ідентифікаторами предметів і позицій |

Структура каталогів наведена в розділі [Proposed project structure](#proposed-project-structure).

### План розробки

- [x] Створити репозиторій GitHub.
- [ ] Налаштувати спільний Unity-проєкт і контроль версій.
- [ ] Створити базовий прототип приміщення та керування від першої особи.
- [ ] Реалізувати підбирання, розміщення предметів і відстеження прогресу.
- [ ] Створити завершений вертикальний зріз: одна полиця та десять предметів.
- [ ] Розробити оточення крамниці та святкові товари.
- [ ] Додати звуки, освітлення, меню та локальні збереження.
- [ ] Провести тестування, оптимізацію та підготувати збірку для Windows.
- [ ] Підготувати сторінку Steam і матеріали для релізу.

### Спільна розробка

На обох комп'ютерах використовується однакова версія Unity Editor. Перед початком роботи необхідно отримувати актуальні зміни, для великих завдань створювати окремі гілки та об'єднувати їх із `main` через pull requests.

Файли `.meta` необхідно додавати до Git разом із відповідними ресурсами. Згенеровані каталоги `Library/`, `Temp/` і `Logs/` не слід додавати до репозиторію. Варто уникати одночасного редагування однієї сцени або префаба. За потреби Git LFS налаштовується до додавання великих бінарних ресурсів.

---

## Project status / Стан проєкту

**Pre-production / Підготовчий етап.**

Features, architecture and scope are subject to change during development.

Функціональність, архітектура та обсяг проєкту можуть змінюватися в процесі розробки.

## License / Ліцензія

No open-source license has been granted. Third-party assets remain subject to their respective licenses.

Ліцензію з відкритим вихідним кодом не надано. Сторонні ресурси використовуються відповідно до умов їхніх ліцензій.
