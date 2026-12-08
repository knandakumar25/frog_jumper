using System;
using System.Collections.Generic;

// LINQ methods added after .NET Standard 2.1 that the original sources (net10.0) call.
// They follow the .NET implementations so results and exceptions match:
//  - null source or selector: ArgumentNullException;
//  - the first element wins a tie (MinBy keeps the earliest minimum, MaxBy the earliest maximum);
//  - an empty sequence returns null for a reference-type key, but throws InvalidOperationException
//    when the element type cannot be null (value types).
namespace System.Linq
{
    /// <summary>Polyfills for <c>Enumerable.MinBy</c> and <c>Enumerable.MaxBy</c> (.NET 6).</summary>
    public static class EnumerableCompat
    {
        /// <summary>Returns the element whose key is smallest, using the default comparer.</summary>
        public static TSource? MinBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
            => ExtremeBy(source, keySelector, Comparer<TKey>.Default, wantMax: false);

        /// <summary>Returns the element whose key is smallest, using <paramref name="comparer"/>.</summary>
        public static TSource? MinBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IComparer<TKey>? comparer)
            => ExtremeBy(source, keySelector, comparer ?? Comparer<TKey>.Default, wantMax: false);

        /// <summary>Returns the element whose key is largest, using the default comparer.</summary>
        public static TSource? MaxBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
            => ExtremeBy(source, keySelector, Comparer<TKey>.Default, wantMax: true);

        /// <summary>Returns the element whose key is largest, using <paramref name="comparer"/>.</summary>
        public static TSource? MaxBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IComparer<TKey>? comparer)
            => ExtremeBy(source, keySelector, comparer ?? Comparer<TKey>.Default, wantMax: true);

        /// <summary>Shared scan: keeps the first element whose key beats every earlier one.</summary>
        private static TSource? ExtremeBy<TSource, TKey>(IEnumerable<TSource> source, Func<TSource, TKey> keySelector, IComparer<TKey> comparer, bool wantMax)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));

            using var e = source.GetEnumerator();
            if (!e.MoveNext())
            {
                // .NET: reference types (and Nullable<T>) yield null; other value types throw.
                if (default(TSource) is null) return default;
                throw new InvalidOperationException("Sequence contains no elements");
            }

            TSource best = e.Current;
            TKey bestKey = keySelector(best);
            while (e.MoveNext())
            {
                TSource item = e.Current;
                TKey key = keySelector(item);
                int c = comparer.Compare(key, bestKey);
                // Strict comparison keeps the earlier element on ties, as .NET does.
                if (wantMax ? c > 0 : c < 0) { best = item; bestKey = key; }
            }
            return best;
        }
    }
}
