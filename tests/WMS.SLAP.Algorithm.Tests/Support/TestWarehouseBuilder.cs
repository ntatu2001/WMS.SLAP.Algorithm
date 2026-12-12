using System.Globalization;

namespace WMS.SLAP.Algorithm.Tests.Support
{
    /// <summary>
    /// Builds an in-memory warehouse (locations, materials, stock, receipt and issue lots)
    /// shaped like the entities EF Core loads, so the scheduling logic can be tested without a database.
    /// </summary>
    public class TestWarehouseBuilder
    {
        public const string DefaultWarehouseId = "WH";

        public Warehouse Warehouse { get; }
        public List<Material> Materials { get; } = new();
        public List<ReceiptLot> ReceiptLots { get; } = new();
        public List<IssueLot> IssueLots { get; } = new();
        public List<MaterialLot> MaterialLots { get; } = new();

        private int _propertyCounter;

        public TestWarehouseBuilder(string warehouseId = DefaultWarehouseId)
        {
            Warehouse = new Warehouse(warehouseId, warehouseId)
            {
                locations = new List<Location>(),
                properties = new List<WarehouseProperty>()
            };

            AddWarehouseProperty("AisleWidth", 3.0);
            AddWarehouseProperty("RackWidth", 1.0);
            AddWarehouseProperty("Dx", 2.0);
            AddWarehouseProperty("Dy", 2.0);
        }

        private string NextPropertyId() => $"P{++_propertyCounter}";

        private static string Format(double value) => value.ToString(CultureInfo.InvariantCulture);

        private void AddWarehouseProperty(string name, double value)
        {
            Warehouse.properties.Add(new WarehouseProperty(NextPropertyId(), name, Format(value), UnitOfMeasure.Meter, Warehouse.warehouseId));
        }

        /// <summary>
        /// Adds a grid of locations: racks x columns x levels (one row per rack).
        /// Location ids follow the "WH.R.J.I.K" format the domain parses.
        /// </summary>
        public TestWarehouseBuilder WithLocations(int racks, int columns, int levels, double length = 1.2, double width = 1.0, double height = 1.0)
        {
            for (int r = 1; r <= racks; r++)
                for (int i = 1; i <= columns; i++)
                    for (int k = 1; k <= levels; k++)
                        AddLocation($"{Warehouse.warehouseId}.{r}.1.{i}.{k}", length, width, height);

            return this;
        }

        public Location AddLocation(string locationId, double length = 1.2, double width = 1.0, double height = 1.0)
        {
            var location = new Location(locationId, Warehouse.warehouseId)
            {
                warehouse = Warehouse,
                materialSubLots = new List<MaterialSubLot>(),
                properties = new List<LocationProperty>
                {
                    new(NextPropertyId(), "Length", Format(length), UnitOfMeasure.Meter, locationId),
                    new(NextPropertyId(), "Width", Format(width), UnitOfMeasure.Meter, locationId),
                    new(NextPropertyId(), "Height", Format(height), UnitOfMeasure.Meter, locationId),
                }
            };

            Warehouse.locations.Add(location);
            return location;
        }

        public Location GetLocation(string locationId) => Warehouse.locations.Single(x => x.locationId == locationId);

        /// <summary>
        /// Adds a material. packetVolume is in cubic meters; tp is the number of picking orders per month.
        /// Pass null for a property to leave it out (simulates incomplete master data).
        /// </summary>
        public Material AddMaterial(string materialId, int? storageLevel = 3, int? packetSize = 10, double? packetVolume = 0.1, int? tp = 30)
        {
            var material = new Material(materialId, $"Material {materialId}", "MC")
            {
                properties = new List<MaterialProperty>()
            };

            if (storageLevel.HasValue)
                material.properties.Add(new MaterialProperty(NextPropertyId(), "StorageLevel", storageLevel.Value.ToString(), UnitOfMeasure.None, materialId));
            if (packetSize.HasValue)
                material.properties.Add(new MaterialProperty(NextPropertyId(), "PacketSize", packetSize.Value.ToString(), UnitOfMeasure.None, materialId));
            if (packetVolume.HasValue)
                material.properties.Add(new MaterialProperty(NextPropertyId(), "VolumePacket", Format(packetVolume.Value), UnitOfMeasure.CubicMeters, materialId));
            if (tp.HasValue)
                material.properties.Add(new MaterialProperty(NextPropertyId(), "Tp", tp.Value.ToString(), UnitOfMeasure.None, materialId));

            Materials.Add(material);
            return material;
        }

        /// <summary>
        /// Adds a pending receipt lot. When material is null the entry references materialId instead
        /// (use an unknown id to simulate a receipt for a material that does not exist).
        /// </summary>
        public ReceiptLot AddReceiptLot(string receiptLotId, Material? material, double quantity, string? materialId = null)
        {
            var id = material?.materialId ?? materialId ?? "UNKNOWN";
            var entry = new InventoryReceiptEntry($"E-{receiptLotId}", "PO", id, id, string.Empty, quantity, receiptLotId, "R1")
            {
                inventoryReceipt = new InventoryReceipt("R1", new DateTime(2026, 1, 1), default, "S", "EMP", Warehouse.warehouseId)
            };

            var lot = new ReceiptLot(receiptLotId, quantity, LotStatus.Pending, entry.inventoryReceiptEntryId)
            {
                inventoryReceiptEntry = entry,
                material = material!
            };

            ReceiptLots.Add(lot);
            return lot;
        }

        public MaterialLot AddMaterialLot(string lotNumber, Material material)
        {
            var lot = new MaterialLot(lotNumber, LotStatus.Done, material.materialId, 0) { material = material };
            MaterialLots.Add(lot);
            return lot;
        }

        /// <summary>
        /// Puts existing stock of a material lot into a location and keeps the lot's existingQuantity in sync.
        /// </summary>
        public MaterialSubLot AddStock(MaterialLot lot, Location location, double quantity, string? subLotId = null)
        {
            var subLot = new MaterialSubLot(subLotId ?? $"{lot.lotNumber}-{location.locationId}-{lot.subLots.Count}", LotStatus.Done, quantity, UnitOfMeasure.None, location.locationId, lot.lotNumber)
            {
                materialLot = lot,
                location = location
            };

            lot.subLots.Add(subLot);
            lot.existingQuantity += quantity;
            location.materialSubLots.Add(subLot);
            return subLot;
        }

        public IssueLot AddIssueLot(string issueLotId, MaterialLot? lot, double quantity, DateTime? issueDate = null)
        {
            var issue = new InventoryIssue($"I-{issueLotId}", issueDate ?? new DateTime(2026, 1, 1), IssueStatus.Pending, "C", "EMP", Warehouse.warehouseId);
            var entry = new InventoryIssueEntry($"IE-{issueLotId}", "PO", quantity, string.Empty, lot?.materialId ?? string.Empty, string.Empty, issueLotId, issue.inventoryIssueId)
            {
                inventoryIssue = issue
            };

            var issueLot = new IssueLot(issueLotId, quantity, LotStatus.Pending, lot?.lotNumber ?? string.Empty, entry.inventoryIssueEntryId)
            {
                materialLot = lot!,
                inventoryIssueEntry = entry
            };

            IssueLots.Add(issueLot);
            return issueLot;
        }
    }
}
