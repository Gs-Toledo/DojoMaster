import React from 'react';
import { PublicEnrollmentForm } from '@/components/enrollment/PublicEnrollmentForm';

export default async function PublicEnrollmentPage({
  params,
}: {
  params: Promise<{ slug: string }>;
}) {
  const { slug } = await params;
  return <PublicEnrollmentForm slug={slug} />;
}
