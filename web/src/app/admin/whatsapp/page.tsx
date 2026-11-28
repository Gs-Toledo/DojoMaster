'use client';

import React from 'react';
import { AdminGuard } from '@/components/admin/AdminGuard';
import { AdminWhatsApp } from '@/components/admin/AdminWhatsApp';

export default function AdminWhatsAppPage() {
  return (
    <AdminGuard>
      <AdminWhatsApp />
    </AdminGuard>
  );
}
