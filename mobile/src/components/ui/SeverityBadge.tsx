import React from 'react';
import { translate } from '@dojomaster/shared/i18n';
import { StatusChip, type StatusChipTone } from './StatusChip';

export interface SeverityBadgeProps {
  severity: string;
  compact?: boolean;
  testID?: string;
}

function mapSeverityToTone(severity: string): StatusChipTone {
  switch (severity.trim().toLowerCase()) {
    case 'critical':
    case 'high':
      return 'error';
    case 'attention':
    case 'medium':
      return 'warning';
    case 'info':
    case 'low':
      return 'info';
    default:
      return 'neutral';
  }
}

export function SeverityBadge({
  severity,
  compact = true,
  testID,
}: Readonly<SeverityBadgeProps>) {
  const key = `portal.health.severity.${severity}`;
  const translated = translate(key);
  const label = translated === key ? severity : translated;

  return (
    <StatusChip
      label={label}
      tone={mapSeverityToTone(severity)}
      compact={compact}
      testID={testID}
    />
  );
}
