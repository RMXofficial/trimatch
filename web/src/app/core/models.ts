/** Shapes of the TriMatch API responses (camelCase, enums as strings). */
export type Id = number | string;
export type Role = 'Purchasing' | 'Warehouse' | 'Finance';

export interface Session {
  token: string;
  email: string;
  role: Role;
}

export interface Supplier {
  id: Id;
  name: string;
}

export interface Product {
  id: Id;
  sku: string;
  name: string;
}

export interface PurchaseOrder {
  id: Id;
  number: string;
  supplierId: Id;
  supplierName: string;
  createdAt: string;
  total: number;
  status: 'Open' | 'PartiallyReceived' | 'Received';
}

export interface PurchaseOrderLine {
  lineNo: number;
  productId: Id;
  sku: string;
  productName: string;
  quantity: number;
  unitPrice: number;
  received: number;
  invoiced: number;
}

export interface PurchaseOrderDetail extends PurchaseOrder {
  lines: PurchaseOrderLine[];
}

export type InvoiceStatus = 'Approved' | 'NeedsReview' | 'ApprovedWithOverride' | 'Rejected';

export interface Invoice {
  id: Id;
  number: string;
  supplierName: string;
  purchaseOrderId: Id;
  purchaseOrderNumber: string;
  total: number;
  status: InvoiceStatus;
  createdAt: string;
}

export interface InvoiceLine {
  lineNo?: number;
  sku: string;
  description: string;
  quantity: number;
  unitPrice: number;
}

export interface Discrepancy {
  code: string;
  lineNo: number | null;
  expected: string | number | null;
  actual: string | number | null;
  message: string;
}

export interface HistoryEntry {
  at: string;
  user: string;
  action: string;
  comment: string | null;
}

export interface InvoiceDetail extends Invoice {
  lines: InvoiceLine[];
  discrepancies: Discrepancy[];
  history: HistoryEntry[];
}

export interface Extraction {
  source: 'claude' | 'rules';
  number: string | null;
  total: number | null;
  lines: InvoiceLine[];
  warnings: string[];
}

export interface Liability {
  supplierId: Id;
  supplierName: string;
  approvedUnpaid: number;
  needsReview: number;
  receivedNotInvoiced: number;
}
