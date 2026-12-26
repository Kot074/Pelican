export const refundsUrl = '/conferencesApi/conferences/refunds';

export interface RefundRecord {
  id: string;
  number: string;
  fullName: string;
  status: string | null;
  lastName: string;
  firstName: string;
  patronymic: string | null;
  conference: string;
  registrationDate: string;
  kind: string;
  dispatchDate: string | null;
  refundDate: string | null;
  deliveryDate: string | null;
  amount: number | null;
  reason: string;
  otherReason: string | null;
  npi: string | null;
}
