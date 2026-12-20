# Hand-written data structures

## BloomFilter

The peer builds a Bloom filter from the chunk indices it currently stores and announces its bit array and hash count. A leecher uses the filter to skip peers that definitely do not have a chunk. A positive answer means “possibly present”; a false positive is handled by a `NotFound` response and trying another peer. The filter never creates false negatives for inserted indices, assuming its bits are not corrupted.

For `m` bits, `n` inserted values, and `k` hash probes, insertion and lookup are **O(k)** and storage is **O(m)** bits. The approximate false-positive probability is `(1 - e^(-kn/m))^k`. The implementation derives multiple probes from SHA-256. The xUnit test checks no false negatives and an observed false-positive rate below 3% at a 1% target on its fixed sample.

## MinHeap

`MinHeap<T>` stores scheduler candidates in an array-backed binary min-heap. Push and pop take **O(log n)**, peek takes **O(1)**, and storage is **O(n)**. The scheduler orders by availability count (fewest peers first) and then playback distance, giving rare chunks priority while preferring chunks close to the current playback cursor when rarity ties.

## ChunkScheduler

The scheduler tracks completed chunks and availability counts. `TryPickNext` scans the configured playback window first (**O(w)**), then pops from the MinHeap until it finds an eligible current entry. Heap insertion/removal is **O(log n)**; a pick may discard stale entries, so its worst case is **O(n log n)**, with lazy deletion amortizing those discards across updates. `UpdateAvailability` scans **O(n)** chunk counts and can push up to `n` changed entries, giving **O(n log n)** worst case. Mark/requeue bookkeeping is **O(1)** / **O(log n)**. The scheduler is rebuilt when a manifest changes and marks chunks already present in local storage as complete.

The peer also announces a Bloom filter, retries a failed chunk from another peer, and verifies every received chunk against the manifest's SHA-256 digest before storing it.
