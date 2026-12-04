export interface PayUtilityBillRequest {
  amount: number;
  paymentDate: string | null;
  meterReading?: number | null;
  previousMeterReading?: number | null;
}
