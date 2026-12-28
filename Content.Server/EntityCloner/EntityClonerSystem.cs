using System;
using System.Globalization;
using System.IO;
using Content.Server.EntityCloner.Components;
using Content.Shared.Interaction;
using Content.Shared.Mind.Components;
using Content.Shared.Popups;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;

namespace Content.Server.EntityCloner;

/// <summary>
/// Клонирует предмет через сериализацию сущности в YAML и загрузку как новой сущности.
/// Переносятся все компоненты, включая добавленные в рантайме, и изменённые [DataField]-поля.
/// </summary>
public sealed class EntityClonerSystem : EntitySystem
{
    [Dependency] private readonly MapLoaderSystem _mapLoader = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EntityClonerComponent, AfterInteractEvent>(OnAfterInteract);
    }

    private void OnAfterInteract(Entity<EntityClonerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (target == ent.Owner)
            return;

        // Карты, сетки и сущности с разумом (игроки/мобы) не клонируем.
        if (IsCloneRestricted(target))
        {
            _popup.PopupEntity("Это нельзя клонировать.", ent.Owner, args.User);
            return;
        }

        if (!TryClone(target, out var clone))
        {
            _popup.PopupEntity("Не удалось склонировать предмет.", ent.Owner, args.User);
            return;
        }

        // Клон загружается в null-space — переносим его к пользователю.
        var coords = _transform.GetMoverCoordinates(args.User);
        _transform.SetCoordinates(clone, coords);

        args.Handled = true;
        _popup.PopupEntity("Предмет склонирован.", clone, args.User);

        if (ent.Comp.DeleteOriginal)
            QueueDel(target);

        if (ent.Comp.DeleteSelf)
            QueueDel(ent.Owner);
    }

    /// <summary>
    /// Запрещено ли клонировать сущность: карты, сетки и сущности с разумом (игроки/мобы).
    /// </summary>
    public bool IsCloneRestricted(EntityUid target)
    {
        return HasComp<MapComponent>(target)
            || HasComp<MapGridComponent>(target)
            || HasComp<MindContainerComponent>(target);
    }

    /// <summary>
    /// Сериализует сущность и загружает её копию в null-space. Клон получает новый EntityUid.
    /// </summary>
    public bool TryClone(EntityUid target, out EntityUid clone)
    {
        clone = EntityUid.Invalid;

        string yaml;
        try
        {
            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            if (!_mapLoader.TrySaveEntity(target, writer))
                return false;

            yaml = writer.ToString();
        }
        catch (Exception e)
        {
            Log.Error($"EntityCloner: не удалось сериализовать {ToPrettyString(target)}: {e}");
            return false;
        }

        using var reader = new StringReader(yaml);
        if (!_mapLoader.TryLoadEntity(reader, "EntityCloner", out var loaded) || loaded is not { } cloneEnt)
            return false;

        clone = cloneEnt.Owner;
        return true;
    }
}
