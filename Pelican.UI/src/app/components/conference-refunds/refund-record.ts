export const refundsUrl = '/conferencesApi/conferences/refunds';

export const refundSourceLabels = {
  conference: 'Конференция',
  'electronic-edition': 'Эл. издание',
  other: 'Прочее',
} as const;

export interface RefundRecord {
  id: string;
  number: string;
  fullName: string;
  status: string | null;
  lastName: string;
  firstName: string;
  patronymic: string | null;
  conference: string;
  sourceKind: keyof typeof refundSourceLabels;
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
