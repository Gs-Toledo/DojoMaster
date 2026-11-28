import React from 'react';
import { StyleSheet } from 'react-native';
import { Chip } from 'react-native-paper';

export type StatusChipTone = 'success' | 'warning' | 'error' | 'info' | 'neutral';

export interface StatusChipProps {
  label: string;
  tone?: StatusChipTone;
  icon?: string;
  compact?: boolean;
  testID?: string;
}

const TONE_COLORS: Record<StatusChipTone, { background: string; text: string }> = {
  success: { background: '#DCFCE7', text: '#166534' },
  warning: { background: '#FEF3C7', text: '#92400E' },
  error: { background: '#FEE2E2', text: '#991B1B' },
  info: { background: '#DBEAFE', text: '#1E40AF' },
  neutral: { background: '#E2E8F0', text: '#334155' },
};

export function StatusChip({
  label,
  tone = 'neutral',
  icon,
  compact = true,
  testID,
}: Readonly<StatusChipProps>) {
  const palette = TONE_COLORS[tone];

  return (
    <Chip
      compact={compact}
      icon={icon}
      testID={testID}
      style={[styles.chip, { backgroundColor: palette.background }]}
      textStyle={[styles.text, { color: palette.text }]}
    >
      {label}
    </Chip>
  );
}

const styles = StyleSheet.create({
  chip: {
    alignSelf: 'flex-start',
  },
  text: {
    fontWeight: '600',
    fontSize: 12,
  },
});
