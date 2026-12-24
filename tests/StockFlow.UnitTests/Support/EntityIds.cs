using System.Reflection;
using StockFlow.Domain.Entities;

namespace StockFlow.UnitTests.Support;

internal static class EntityIds
{
    public static T WithId<T>(this T entity, long id)
        where T : class
    {
        typeof(T).GetProperty("Id")!.SetValue(entity, id);

        return entity;
    }

    public static Order WithoutLoadedItems(this Order order)
    {
        var items = typeof(Order).GetField("_items", BindingFlags.Instance | BindingFlags.NonPublic)!;

        ((List<OrderItem>)items.GetValue(order)!).Clear();

        return order;
    }
}
