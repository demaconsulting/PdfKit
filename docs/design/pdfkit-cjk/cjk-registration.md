## CjkRegistration

![PdfKitCjk Structure](PdfKitCjkView.svg)

### Purpose

The `CjkRegistration` unit is the public face of the package and its adapter to PdfKitCore. Its single responsibility
is to register the package's data as a provider of predefined CMaps with `PdfPredefinedCMaps`, explicitly through
`PdfKitCjk.Register()` or when PdfKitCore discovers the package by name, and to serve the data to it through the
provider contract.

Source files: `src/DemaConsulting.PdfKit.CJK/PdfKitCjk.cs` and `src/DemaConsulting.PdfKit.CJK/CjkCMapProvider.cs`
(namespace documentation in `NamespaceDoc.cs`).

### Data Model

- **PdfKitCjk** (public static class): `Provider` (the single `IPdfPredefinedCMapProvider`, created once), `CMapNames`
  (a copy of the names of `CjkCMapData`), and `Register()`.
- **CjkCMapProvider** (internal sealed class, stateless): implements `IPdfPredefinedCMapProvider`.

### Key Methods

**PdfKitCjk.Register()**: calls `PdfPredefinedCMaps.Register(Provider)`, which does nothing when the instance is already
registered. PdfKitCore's discovery calls exactly this method (its name and the type's full name are constants of
PdfKitCore: `DemaConsulting.PdfKit.CJK.PdfKitCjk.Register`, a public static method without parameters), so renaming it
would break discovery.

**CjkCMapProvider.TryGetCMap(name, out data)**: asks `CjkCMapData.ReadBytes(name)`; returns true with the bytes when the
package carries the CMap and false with empty data otherwise.

### Error Handling

`ArgumentNullException` for a null name; unknown names are not errors. The provider never throws for names from
documents.

### Dependencies

- **CjkCMapData** — the data.
- **PdfPredefinedCMaps** and **IPdfPredefinedCMapProvider** (PdfKitCore, CMapParser unit) — the registry and the
  contract.

### Callers

- **PdfKitCore** — discovers the package and calls `Register()` by reflection; consumers call `Register()` directly in
  trimmed or ahead-of-time compiled applications.
