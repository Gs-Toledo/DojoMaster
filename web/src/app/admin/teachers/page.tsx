'use client';

import React from 'react';
import { AdminGuard } from '@/components/admin/AdminGuard';
import { AdminTeachers } from '@/components/admin/AdminTeachers';

export default function AdminTeachersPage() {
  return (
    <AdminGuard>
      <AdminTeachers />
    </AdminGuard>
  );
}
