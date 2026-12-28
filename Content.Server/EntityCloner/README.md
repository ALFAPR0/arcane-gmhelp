# Entity Cloner для Space Station 14 (Arcane / Trauma fork)

Предмет `EntityCloner` — **«дубликатор»** в игре. В спаун-меню он отображается как **«дубликатор [ADMIN]»**: за это отвечает поле `suffix: ADMIN`, которое движок показывает только в меню спавна и не добавляет к имени в игре.

При использовании на другом предмете создаёт его полную копию с новым `EntityUid`.

Клонирование идёт через встроенную сериализацию сущности RobustToolbox: цель вместе с дочерними сущностями (содержимым контейнеров) сохраняется в YAML в памяти и загружается как новая сущность. Поэтому переносятся все компоненты, включая добавленные в рантайме (например, через VV), и изменённые `[DataField]`-поля.

## Важно

Одного `loadprototype` недостаточно: команда загружает только YAML-прототипы и не добавляет C#-код. Чтобы предмет и команда работали, сервер должен быть собран с файлами из `Content.Server/EntityCloner/`.

## Состав

| Путь | Что это |
| --- | --- |
| `Content.Server/EntityCloner/Components/EntityClonerComponent.cs` | компонент `EntityCloner` (`deleteOriginal`, `deleteSelf`) |
| `Content.Server/EntityCloner/EntityClonerSystem.cs` | серверная система клонирования |
| `Content.Server/EntityCloner/EntityClonerCommand.cs` | админ-команда `cloneitem` |
| `Resources/Prototypes/Entities/Objects/Specific/entity_cloner.yml` | прототип предмета `EntityCloner` (`name: дубликатор`, `suffix: ADMIN`) |

## Установка в форк Arcane / Trauma

Файлы уже лежат в форке по нужным путям — достаточно пересобрать сервер. Клиентскую часть менять не нужно: клиент игнорирует неизвестный ему серверный компонент `EntityCloner`.

API сверен с `ArcaneSS14/arcane-new` (движок `Trauma-Station/QuietToolbox`, коммит сабмодуля `ac81628b9be0f6656d3abb6f744ebf391bfff059`, 28.12.2026): используются `MapLoaderSystem.TrySaveEntity` / `TryLoadEntity`, `SharedTransformSystem.GetMoverCoordinates` / `SetCoordinates`, `AdminCommand(AdminFlags.Spawn)`, поле `suffix` у `EntityPrototype`.

## Загрузка прототипа через `loadprototype` (для ГМ)

Нужна уже собранная сборка сервера с C#-кодом выше.

1. В консоли клиента (клавиша `` ` ` / `~`) выполнить `loadprototype` без аргументов.
2. В открывшемся окне выбрать `Resources/Prototypes/Entities/Objects/Specific/entity_cloner.yml`.
3. Сервер загрузит прототип и разошлёт его всем клиентам; в логе будет `Loaded adminbus prototype data.`
4. В спаун-меню ищи `дубликатор [ADMIN]` (ID `EntityCloner`) и применяй на нужном предмете.

Прототипы, загруженные через `loadprototype`, живут до перезапуска сервера. Спрайт используется стоковый (`Objects/Tools/hand_labeler.rsi`), поэтому загружать ресурсы не нужно.

## Админ-команда `cloneitem`

Доступна админам с флагом `Spawn`; выполняется из консоли клиента (клавиша `` ` ` / `~`):

- `cloneitem <uid>` — клонировать сущность с указанным UID (NetEntity) и положить клон у ног персонажа.

Команда `clone` в Arcane уже занята Toolshed-командой клонирования гуманоидов (`clone humanoidappearance`, `clone comps`, `clone equipment`, `clone implants`, `clone storage`), поэтому наша команда называется `cloneitem`, чтобы не переопределять существующую.

Для работы команды сервер должен быть собран с `EntityClonerCommand.cs`.

## Настройки

В `entity_cloner.yml` в блок `EntityCloner` можно добавить:

```yaml
  - type: EntityCloner
    deleteOriginal: true   # удалить исходный предмет после клонирования
    deleteSelf: true       # удалить сам копир после использования
```

## Ограничения

- Не клонируются карты, сетки и сущности с `MindContainerComponent` (игроки/мобы).
- Не переносятся поля, не участвующие в сериализации (обычные приватные поля без `[DataField]`), и ссылки на внешние сущности (сети, провода и т.п.) — как при сохранении карты.
- Клон всегда получает новый `EntityUid`; prototype-ID остаётся как у оригинала.
- Спрайт `hand_labeler.rsi` — временная заглушка; для своего спрайта добавьте `.rsi` в `Resources/Textures` и поменяйте `Sprite`/`Item`.
