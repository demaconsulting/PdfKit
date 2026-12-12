// The tests share the process-wide registry of predefined CMap providers (and reset it to test discovery), so all of
// them run in one collection, one after the other.
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]
