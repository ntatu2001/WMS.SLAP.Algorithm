namespace WMS.SLAP.Algorithm.Algorithm.Helpers
{
    /// <summary>
    /// Splits receipt lots into sublots, each holding as many whole packets as fit into one
    /// standard (empty) location. The last sublot of a lot holds the remainder.
    /// </summary>
    public class ReceiptLotSplitter
    {
        private readonly IReadOnlyList<ReceiptLot> receiptLots;
        private readonly double locationVolume;

        /// <param name="receiptLots">Lots whose material has valid PacketSize and packet volume.</param>
        /// <param name="locationVolume">Volume (m3) of a standard location of the warehouse.</param>
        public ReceiptLotSplitter(IReadOnlyList<ReceiptLot> receiptLots, double locationVolume)
        {
            this.receiptLots = receiptLots;
            this.locationVolume = locationVolume;
        }

        /// <summary>Number of whole packets of a material that fit into one standard location.</summary>
        public int GetPacketQuantityPerLocation(Material? material)
        {
            var packetVolume = material?.GetPacketVolume() ?? 0;
            if (locationVolume <= 0 || packetVolume <= 0)
                return 0;

            // Tolerance for floating-point error: 1.2 / 0.1 evaluates to 11.999999999999998,
            // which plain Math.Floor turns into 11 packets instead of 12.
            return (int)Math.Floor(locationVolume / packetVolume + 1e-9);
        }

        /// <summary>
        /// Split receipt lots into sublots (without location yet) based on the location volume.
        /// Lots whose packets do not fit into a location produce no sublot; the caller reports them.
        /// </summary>
        public IEnumerable<ReceiptSublot> GetReceiptSubLots()
        {
            foreach (var receiptLot in this.receiptLots)
            {
                var material = receiptLot.material;
                if (material is null)
                    continue;

                int packetQuantityPerLocation = GetPacketQuantityPerLocation(material);
                int packetSize = material.GetPacketSize();
                if (packetQuantityPerLocation <= 0 || packetSize <= 0 || receiptLot.importedQuantity <= 0)
                    continue;

                double quantityPerLocation = (double)packetSize * packetQuantityPerLocation;
                int lotPacketQuantity = (int)Math.Ceiling(receiptLot.importedQuantity / packetSize);
                int subLotCount = (int)Math.Ceiling((double)lotPacketQuantity / packetQuantityPerLocation);

                for (int subLotIndex = 0; subLotIndex < subLotCount; subLotIndex++)
                {
                    double subLotQuantity = subLotIndex == subLotCount - 1
                        ? receiptLot.importedQuantity - quantityPerLocation * subLotIndex
                        : quantityPerLocation;

                    var receiptSubLot = new ReceiptSublot(receiptSublotId: $"{receiptLot.receiptLotId}_{subLotIndex}",
                                                          importedQuantity: subLotQuantity,
                                                          subLotStatus: LotStatus.Pending,
                                                          unitOfMeasure: UnitOfMeasure.None,
                                                          locationId: string.Empty,
                                                          receiptLotId: receiptLot.receiptLotId);

                    receiptSubLot.UpdateReceiptLot(receiptLot);
                    yield return receiptSubLot;
                }
            }
        }
    }
}
