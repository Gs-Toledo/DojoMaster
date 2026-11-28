'use client';

import React from 'react';
import { AdminBilling } from '@/components/admin/AdminBilling';
import { AdminGuard } from '@/components/admin/AdminGuard';

export default function AdminBillingPage() {
  return (
    <AdminGuard>
      <AdminBilling />
    </AdminGuard>
  );
}
