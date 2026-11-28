'use client';

import React from 'react';
import { AdminGuard } from '@/components/admin/AdminGuard';
import { AdminModalities } from '@/components/admin/AdminModalities';

export default function AdminModalitiesPage() {
  return (
    <AdminGuard>
      <AdminModalities />
    </AdminGuard>
  );
}
