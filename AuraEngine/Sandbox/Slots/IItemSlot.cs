using System;
using System.Text.Json.Serialization;

namespace AuraEngine.Sandbox.Slots;

public interface IItemSlot
{
    [JsonIgnore]
    int Id { get; }

    ItemRegistery Stored { get; set; } 
    object SlotData { get; set; }
    int Port { get; }

    /// <summary>
    /// Try insert the specified item, and returns the rest items registry which is not inserted to this slot after acceptance.
    /// </summary>
    /// <param name="item">The item registry to be accepted. Cannot be null.</param>
    /// <returns>An ItemRegistery instance representing the items which is not inserted into this slot after the acceptance operation.</returns>
    ItemRegistery TryInsert(ItemRegistery item);

    /// <summary>
    /// Validate whether this slot is suitable to merge this item. Calling this method won't insert the item into this slot.
    /// </summary>
    /// <param name="item"></param>
    /// <returns>False if this slot contains no item. Otherwise, returns whether a positive amount of the item registery given can be insert into this slot.</returns>
    bool CanMerge(ItemRegistery item);

    /// <summary>
    /// Retrieves a collection of items from the registry, up to the specified maximum count. Then remove the count of retrieved items from this slot.
    /// </summary>
    /// <param name="count">The maximum number of items to fetch from the registry. Must be greater than or equal to zero.</param>
    /// <returns>An ItemRegistery containing up to the specified number of items. The collection may contain fewer items if the
    /// registry has fewer available.</returns>
    ItemRegistery Fetch(long count);

    /// <summary>
    /// Attempts to replace the current item registry with the specified item registry and returns the previous item registry if
    /// the swap is successful.
    /// </summary>
    /// <param name="item">The new <see cref="ItemRegistery"/> instance to attempt to set as the current registry. Cannot be null.</param>
    /// <returns>The previous <see cref="ItemRegistery"/> instance if the swap is successful; otherwise, the specified item registry if the swap
    /// did not occur.</returns>
    ItemRegistery TrySwap(ItemRegistery item);
}