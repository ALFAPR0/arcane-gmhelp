# Entity Cloner для Space Station 14 (Arcane / Trauma fork)

Предмет `EntityCloner` — **«дубликатор»** в игре (русская локализация). В спаун-меню он отображается как **«дубликатор [ADMIN]»**: за это отвечает поле `suffix: ADMIN`, которое движок показывает только в меню спавна и не добавляет к имени в игре.

Использовать предмет и команду могут только администраторы с флагом `Spawn`: взаимодействие с дубликатором проверяет `IAdminManager.HasAdminFlag(user, AdminFlags.Spawn)`, а команда `cloneitem` помечена `[AdminCommand(AdminFlags.Spawn)]`.

При использовании на другом предмете создаёт его полную копию с новым `EntityUid`. Повторное использование ограничено компонентом `UseDelay` (в прототипе 1 секунда): система проверяет задержку и запускает её через `UseDelaySystem` после успешного клонирования.

Клонирование идёт через встроенную сериализацию сущности RobustToolbox: цель вместе с дочерними сущностями (содержимым контейнеров) сохраняется в YAML в памяти через `EntitySerializer` напрямую (без `MapLoaderSystem.TrySaveEntity`, который поднимает глобальный `BeforeSerializationEvent` для всей карты и запускает хуки сохранения карты) и загружается как новая сущность через `MapLoaderSystem.TryLoadEntity`. Используется `MissingEntityBehaviour.Ignore`: внешние ссылки на сущности вне дерева цели сохраняются как `invalid` и не подтягивают в граф сущности из null-space (например, `MindBase`); перед загрузкой фактический набор `serializer.EntityData` сверяется с проверенным Transform-поддеревом цели. Поэтому переносятся сериализуемые компоненты, включая добавленные в рантайме (например, через VV), и изменённые поля с `[DataField]`. Компоненты, исключённые из YAML через `[UnsavedComponent]` (например, `SoftCritSlowdownSuppressedComponent`), не сохраняются и в копию не попадают.

## Важно

Одного `loadprototype` недостаточно: команда загружает только YAML-прототипы и не добавляет C#-код. Чтобы предмет и команда работали, сервер должен быть собран с файлами из `Content.Server/EntityCloner/`. Для локализации также нужны FTL-файлы из `Resources/Locale/en-US/_Arcane/entity-cloner.ftl` и `Resources/Locale/ru-RU/_Arcane/entity-cloner.ftl`.

## Состав

| Путь | Что это |
| --- | --- |
| `Content.Server/EntityCloner/Components/EntityClonerComponent.cs` | компонент `EntityCloner` (`deleteOriginal`, `deleteSelf`) |
| `Content.Server/EntityCloner/EntityClonerSystem.cs` | серверная система клонирования |
| `Content.Server/EntityCloner/EntityClonerCommand.cs` | админ-команда `cloneitem` |
| `Resources/Prototypes/Entities/Objects/Specific/entity_cloner.yml` | прототип предмета `EntityCloner` (английские `name`/`description`, `suffix: ADMIN`) |
| `Resources/Locale/en-US/_Arcane/entity-cloner.ftl` | английские сообщения предмета и команды |
| `Resources/Locale/ru-RU/_Arcane/entity-cloner.ftl` | русские сообщения, имя `дубликатор` и описание (`ent-EntityCloner`) |

## Установка в форк Arcane / Trauma

Файлы уже лежат в форке по нужным путям — достаточно пересобрать сервер. Клиентскую часть менять не нужно: клиент игнорирует неизвестный ему серверный компонент `EntityCloner`.

API сверен с `ArcaneSS14/arcane-new` (движок `Trauma-Station/QuietToolbox`, коммит сабмодуля `ac81628b9be0f6656d3abb6f744ebf391bfff059`, 28.12.2026): используются `EntitySerializer` (`SerializeEntityRecursive`, `Write`, `EntityData`) с `MissingEntityBehaviour.Ignore` и записью YAML через `YamlDocument`/`YamlStream`/`YamlMappingFix`, `MapLoaderSystem.TryLoadEntity`, `SharedTransformSystem.GetMoverCoordinates` / `SetCoordinates` (в команде — через `IEntityManager.System<SharedTransformSystem>()`), `UseDelaySystem.IsDelayed` / `TryResetDelay`, `IAdminManager.HasAdminFlag`, `TransformComponent.ChildEnumerator`, `AdminCommand(AdminFlags.Spawn)`, поле `suffix` у `EntityPrototype`.

## Локализация

Английские `name` и `description` заданы в YAML как исходные значения. Русские переводы лежат в `Resources/Locale/ru-RU/_Arcane/entity-cloner.ftl`: `ent-EntityCloner = дубликатор` и `.desc`. Тексты попапов, описание команды, справка и сообщения `cloneitem` вынесены в ключи локализации в `en-US` и `ru-RU` (`entity-cloner-*`, `cmd-cloneitem-*`) и выводятся через `Loc.GetString`.

## Загрузка прототипа через `loadprototype` (для ГМ)

Нужна уже собранная сборка сервера с C#-кодом выше.

1. В консоли клиента (клавиша `` ` `` / `~`) выполнить `loadprototype` без аргументов.
2. В открывшемся окне выбрать `Resources/Prototypes/Entities/Objects/Specific/entity_cloner.yml`.
3. Сервер загрузит прототип и разошлёт его всем клиентам; в логе будет `Loaded adminbus prototype data.`
4. В спаун-меню ищи `дубликатор [ADMIN]` (ID `EntityCloner`) и применяй на нужном предмете.

Прототипы, загруженные через `loadprototype`, живут до перезапуска сервера. Спрайт используется стоковый (`Objects/Tools/hand_labeler.rsi`), поэтому загружать ресурсы не нужно.

## Админ-команда `cloneitem`

Доступна админам с флагом `Spawn`; выполняется из консоли клиента (клавиша `` ` `` / `~`):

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

- Не клонируются карты, сетки и сущности с `MindContainerComponent` (игроки/мобы). Проверка рекурсивная: контейнеры (шкафы, ящики) с такими сущностями внутри тоже клонировать нельзя, так как `EntitySerializer.SerializeEntityRecursive` сохраняет всё дерево дочерних сущностей.
- Лимиты графа: не более 256 сущностей (цель и её Transform-потомки), глубина вложенности не более 32 уровней (корень — уровень 0), размер YAML не более 1 МиБ (1 048 576 символов). При превышении клонирование отклоняется; лимиты применяются и к предмету, и к команде `cloneitem`.
- Внешние ссылки на сущности вне дерева цели при сериализации заменяются на `invalid` и не подтягивают эти сущности в клон (`MissingEntityBehaviour.Ignore`); после сериализации проверяется, что `serializer.EntityData` содержит только сущности из проверенного поддерева.
- Неудачная загрузка клона перехватывается в `TryClone` и возвращает `false`; загрузчик при ошибках сам удаляет частично созданные сущности.
- Не переносятся компоненты с `[UnsavedComponent]` и поля, не участвующие в сериализации (обычные приватные поля без `[DataField]`).
- Клон всегда получает новый `EntityUid`; prototype-ID остаётся как у оригинала.
- Спрайт `hand_labeler.rsi` — временная заглушка; для своего спрайта добавьте `.rsi` в `Resources/Textures` и поменяйте `Sprite`/`Item`.
