// Role: Describes a customer's reservation request as the staff list endpoint returns it.

export interface ReservationItem { id: string; code: string; name: string; }

export interface Reservation {
  reference: string;
  customer: string;
  phone: string;
  store: string;
  storeId: string;
  // The visit date, yyyy-MM-dd.
  visitDate: string;
  requestedAt: string;
  status: string;
  items: ReservationItem[];
}

export interface ReservationList {
  reservations: Reservation[];
  // Customer records the API could not read. Shown to staff so a gap is never silent.
  skipped: number;
  // True when only the newest rows were sent.
  truncated: boolean;
}
