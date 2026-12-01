using System.Runtime.CompilerServices;

// The Edit Mode tests (Assets/ModularSyncedListTests/) may use the module's internal members,
// e.g. module-only bookkeeping that list implementations must not call directly.
// This gives the tests access only; the module itself still never references the tests.
[assembly: InternalsVisibleTo("ModularSyncedListTests")]
