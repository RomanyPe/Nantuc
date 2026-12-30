namespace Nantuc.Kernel.ProcessorSystem;

public sealed partial class Processor
{
    private sealed class MpscRingBuffer<T> where T : struct
    {
        private struct Slot
        {
            public long Sequence;   // «этикетка» слота
            public T Value;
        }

        private readonly Slot[] _slots;
        private readonly int _mask;
        private long _head; // читатель
        private long _tail; // писатель(и)

        public MpscRingBuffer(int capacity)
        {
            if (capacity <= 0 || (capacity & (capacity - 1)) != 0)
                throw new ArgumentException("Capacity must be a power of two", nameof(capacity));

            _slots = new Slot[capacity];
            _mask = capacity - 1;
            for (int i = 0; i < capacity; i++)
                _slots[i].Sequence = i; // изначально слот i ждёт позицию i
        }

        public bool IsEmpty
            => Volatile.Read(ref _head) == Volatile.Read(ref _tail);

        public bool TryEnqueue(T value)
        {
            while (true)
            {
                long tail = Volatile.Read(ref _tail);
                ref Slot slot = ref _slots[tail & _mask];
                long seq = Volatile.Read(ref slot.Sequence);
                long diff = seq - tail;

                if (diff == 0)
                {
                    // Застолбили позицию
                    if (Interlocked.CompareExchange(ref _tail, tail + 1, tail) == tail)
                    {
                        slot.Value = value;                     // обычная запись
                        Volatile.Write(ref slot.Sequence, tail + 1); // release
                        return true;
                    }
                }
                else if (diff < 0)
                {
                    return false; // буфер полон
                }
                // иначе: другой продюсер уже продвинул tail — повторяем
            }
        }

        public bool TryDequeue(out T value)
        {
            while (true)
            {
                long head = Volatile.Read(ref _head);
                ref Slot slot = ref _slots[head & _mask];
                long seq = Volatile.Read(ref slot.Sequence);
                long diff = seq - (head + 1);

                if (diff == 0)
                {
                    if (Interlocked.CompareExchange(ref _head, head + 1, head) == head)
                    {
                        value = slot.Value;                            // acquire уже был выше
                        Volatile.Write(ref slot.Sequence, head + _slots.Length); // release для продюсера
                        return true;
                    }
                }
                else if (diff < 0)
                {
                    value = default;
                    return false; // пусто
                }
            }
        }
    }
}