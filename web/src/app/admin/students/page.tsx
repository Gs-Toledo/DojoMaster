'use client';

import React from 'react';
import { AdminGuard } from '@/components/admin/AdminGuard';
import { AdminStudents } from '@/components/admin/AdminStudents';

export default function AdminStudentsPage() {
  return (
    <AdminGuard>
      <AdminStudents />
    </AdminGuard>
  );
}
