using System.Collections;
using System.Linq;

namespace DALHelper.SourceGenerator.Model;

/// <summary>
/// A thin, immutable array wrapper with proper structural equality (element-by-element,
/// via <see cref="IEquatable{T}"/>) instead of the reference equality plain arrays get.
/// Incremental generators MUST hold only value-equatable data in their pipeline (never
/// raw <c>ISymbol</c>/<c>SyntaxNode</c> instances) for the Roslyn driver's caching to
/// actually skip re-generation when nothing meaningful changed; every model type below
/// that holds a collection uses this instead of <c>T[]</c> for exactly that reason.
/// </summary>
public readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IReadOnlyList<T>
    where T : IEquatable<T>
{
    private readonly T[] _items;

    public EquatableArray(IEnumerable<T> items) => _items = items.ToArray();

    public static readonly EquatableArray<T> Empty = new(Array.Empty<T>());

    public int Count => _items.Length;

    public T this[int index] => _items[index];

    public bool Equals(EquatableArray<T> other)
    {
        if (_items == other._items) return true;
        if (_items is null || other._items is null) return _items == other._items;
        if (_items.Length != other._items.Length) return false;

        for (var i = 0; i < _items.Length; i++)
        {
            if (!_items[i].Equals(other._items[i]))
                return false;
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        if (_items is null) return 0;
        var hash = 17;
        foreach (var item in _items)
        {
            hash = unchecked(hash * 31 + item.GetHashCode());
        }
        return hash;
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)(_items ?? Array.Empty<T>())).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public static bool operator ==(EquatableArray<T> left, EquatableArray<T> right) => left.Equals(right);

    public static bool operator !=(EquatableArray<T> left, EquatableArray<T> right) => !left.Equals(right);
}
