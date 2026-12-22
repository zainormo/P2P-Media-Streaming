namespace Common.DataStructures;

/// <summary>
/// Hand-written array-based binary Min-Heap with O(log n) Push and Pop.
/// </summary>
public class MinHeap<T>
{
    readonly IComparer<T> comparer;
    T[] items;
    int count;

    public MinHeap(int initialCapacity = 16, IComparer<T>? comparer = null)
    {
        if (initialCapacity < 1)
            throw new ArgumentOutOfRangeException(nameof(initialCapacity), "Capacity must be at least 1.");

        items = new T[initialCapacity];
        this.comparer = comparer ?? Comparer<T>.Default;
    }

    public int Count => count;
    public bool IsEmpty => count == 0;

    public void Push(T item)
    {
        if (count == items.Length)
            Array.Resize(ref items, items.Length * 2);

        items[count] = item;
        SiftUp(count);
        count++;
    }

    public T Peek()
    {
        if (count == 0)
            throw new InvalidOperationException("Heap is empty.");
        return items[0];
    }

    public T Pop()
    {
        if (count == 0)
            throw new InvalidOperationException("Heap is empty.");

        var root = items[0];
        count--;
        if (count > 0)
        {
            items[0] = items[count];
            items[count] = default!;
            SiftDown(0);
        }
        else
        {
            items[0] = default!;
        }
        return root;
    }

    public bool TryPop(out T item)
    {
        if (count == 0)
        {
            item = default!;
            return false;
        }

        item = Pop();
        return true;
    }

    public void Clear()
    {
        Array.Clear(items, 0, count);
        count = 0;
    }

    void SiftUp(int index)
    {
        while (index > 0)
        {
            var parent = (index - 1) / 2;
            if (comparer.Compare(items[index], items[parent]) >= 0)
                break;

            (items[index], items[parent]) = (items[parent], items[index]);
            index = parent;
        }
    }

    void SiftDown(int index)
    {
        while (true)
        {
            var left = 2 * index + 1;
            var right = left + 1;
            var smallest = index;

            if (left < count && comparer.Compare(items[left], items[smallest]) < 0)
                smallest = left;
            if (right < count && comparer.Compare(items[right], items[smallest]) < 0)
                smallest = right;

            if (smallest == index)
                break;

            (items[index], items[smallest]) = (items[smallest], items[index]);
            index = smallest;
        }
    }
}

