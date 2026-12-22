export interface Document {
  id: number;
  title: string;
  description?: string;
  filePath: string;
  fileSize: number;
  createdAt: string;
  updatedAt?: string;
  createdByAdminId?: number | null;
  createdByAdminUsername?: string | null;
}

export interface DocumentFormData {
  title: string;
  description?: string;
}