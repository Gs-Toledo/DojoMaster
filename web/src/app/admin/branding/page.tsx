'use client';

import React from 'react';
import { AdminBranding } from '@/components/admin/AdminBranding';
import { AdminGuard } from '@/components/admin/AdminGuard';

export default function AdminBrandingPage() {
  return (
    <AdminGuard>
      <AdminBranding />
    </AdminGuard>
  );
}
