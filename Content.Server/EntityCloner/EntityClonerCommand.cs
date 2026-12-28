using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server.EntityCloner;

/// <summary>
/// Админ-команда: без аргументов создаёт клонирующее устройство, с UID — клонирует сущность.
/// </summary>
[AdminCommand(AdminFlags.Spawn)]
public sealed class EntityClonerCommand : IConsoleCommand
{
    [Dependency] private readonly IEntityManager _entities = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public string Command => "entitycloner";
    public string Description => "Создаёт клонирующее устройство или клонирует сущность по UID.";
    public string Help => "Использование: entitycloner — создать устройство; entitycloner <uid> — клонировать сущность.";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length > 1)
        {
            shell.WriteError(Help);
            return;
        }

        if (shell.Player?.AttachedEntity is not { } player)
        {
            shell.WriteError("Команду можно выполнить только от лица персонажа.");
            return;
        }

        var coords = _transform.GetMoverCoordinates(player);

        if (args.Length == 0)
        {
            if (!_prototypes.HasIndex<EntityPrototype>("EntityCloner"))
            {
                shell.WriteError("Прототип EntityCloner не загружен на сервере.");
                return;
            }

            var cloner = _entities.Spawn("EntityCloner", coords);
            shell.WriteLine($"Клонирующее устройство создано (UID: {_entities.GetNetEntity(cloner)}).");
            return;
        }

        if (!NetEntity.TryParse(args[0], out var netEntity)
            || !_entities.TryGetEntity(netEntity, out var targetUid)
            || targetUid is not { } target)
        {
            shell.WriteError($"Сущность с UID {args[0]} не найдена.");
            return;
        }

        if (target == player)
        {
            shell.WriteError("Нельзя клонировать самого себя.");
            return;
        }

        var clonerSystem = _entities.System<EntityClonerSystem>();
        if (clonerSystem.IsCloneRestricted(target))
        {
            shell.WriteError("Эту сущность нельзя клонировать.");
            return;
        }

        if (!clonerSystem.TryClone(target, out var clone))
        {
            shell.WriteError("Не удалось склонировать сущность.");
            return;
        }

        _transform.SetCoordinates(clone, coords);
        shell.WriteLine($"Сущность склонирована (UID клона: {_entities.GetNetEntity(clone)}).");
    }
}
