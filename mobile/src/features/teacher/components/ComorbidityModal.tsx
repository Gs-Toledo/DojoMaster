import React, { useEffect, useState } from 'react';
import { Modal, StyleSheet, View } from 'react-native';
import { Button, Card, Chip, HelperText, Text, TextInput, useTheme } from 'react-native-paper';
import { translate } from '@dojomaster/shared/i18n';
import type { ComorbidityFlagDto } from '@dojomaster/shared/types';
import type { ComorbiditySeverityLevel } from '@/features/teacher/utils/studentFilters';

export interface ComorbidityFormValues {
  title: string;
  description: string | null;
  severity: ComorbiditySeverityLevel;
  isActive: boolean;
}

export interface ComorbidityModalProps {
  visible: boolean;
  initialFlag?: ComorbidityFlagDto | null;
  isSubmitting?: boolean;
  onDismiss: () => void;
  onSubmit: (values: ComorbidityFormValues) => void | Promise<void>;
}

const SEVERITY_OPTIONS: readonly ComorbiditySeverityLevel[] = ['Info', 'Attention', 'Critical'];

function toSeverityLevel(severity?: string | null): ComorbiditySeverityLevel {
  switch ((severity ?? '').trim().toLowerCase()) {
    case 'critical':
    case 'high':
      return 'Critical';
    case 'attention':
    case 'medium':
      return 'Attention';
    default:
      return 'Info';
  }
}

export function ComorbidityModal({
  visible,
  initialFlag,
  isSubmitting = false,
  onDismiss,
  onSubmit,
}: Readonly<ComorbidityModalProps>) {
  const theme = useTheme();
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [severity, setSeverity] = useState<ComorbiditySeverityLevel>('Attention');
  const [validationError, setValidationError] = useState<string | null>(null);

  useEffect(() => {
    if (!visible) {
      return;
    }
    setTitle(initialFlag?.title ?? '');
    setDescription(initialFlag?.description ?? '');
    setSeverity(initialFlag ? toSeverityLevel(initialFlag.severity) : 'Attention');
    setValidationError(null);
  }, [visible, initialFlag]);

  const handleSave = () => {
    const trimmedTitle = title.trim();
    if (!trimmedTitle) {
      setValidationError(translate('auth.requiredFields'));
      return;
    }

    const trimmedDescription = description.trim();
    void onSubmit({
      title: trimmedTitle,
      description: trimmedDescription || null,
      severity,
      isActive: initialFlag?.isActive ?? true,
    });
  };

  const modalTitle = initialFlag
    ? translate('teacher.drawer.editComorbidity')
    : translate('teacher.drawer.addComorbidity');

  return (
    <Modal
      visible={visible}
      transparent
      animationType="fade"
      onRequestClose={onDismiss}
      testID="comorbidity-modal"
    >
      <View style={styles.backdrop}>
        <Card mode="elevated" style={[styles.card, { backgroundColor: theme.colors.surface }]}>
          <Card.Content style={styles.content}>
            <Text variant="titleMedium" style={styles.title}>
              {modalTitle}
            </Text>

            <TextInput
              mode="outlined"
              label={translate('teacher.drawer.titleLabel')}
              value={title}
              onChangeText={(value) => {
                setTitle(value);
                if (validationError) {
                  setValidationError(null);
                }
              }}
              editable={!isSubmitting}
              testID="input-comorbidity-title"
            />

            <TextInput
              mode="outlined"
              label={translate('teacher.drawer.descriptionLabel')}
              value={description}
              onChangeText={setDescription}
              multiline
              numberOfLines={3}
              editable={!isSubmitting}
              testID="input-comorbidity-description"
            />

            <View style={styles.severitySection}>
              <Text variant="labelMedium" style={{ color: theme.colors.onSurfaceVariant }}>
                {translate('teacher.drawer.severityLabel')}
              </Text>
              <View style={styles.severityRow}>
                {SEVERITY_OPTIONS.map((option) => {
                  const selected = severity === option;
                  return (
                    <Chip
                      key={option}
                      selected={selected}
                      mode={selected ? 'flat' : 'outlined'}
                      onPress={() => setSeverity(option)}
                      disabled={isSubmitting}
                      testID={`severity-option-${option}`}
                    >
                      {translate(`teacher.drawer.severity.${option}`)}
                    </Chip>
                  );
                })}
              </View>
            </View>

            {validationError ? (
              <HelperText type="error" visible testID="comorbidity-validation-error">
                {validationError}
              </HelperText>
            ) : null}

            <View style={styles.actions}>
              <Button
                mode="text"
                onPress={onDismiss}
                disabled={isSubmitting}
                testID="button-cancel-comorbidity"
              >
                {translate('common.cancel')}
              </Button>
              <Button
                mode="contained"
                onPress={handleSave}
                loading={isSubmitting}
                disabled={isSubmitting}
                testID="button-save-comorbidity"
              >
                {translate('teacher.drawer.saveComorbidity')}
              </Button>
            </View>
          </Card.Content>
        </Card>
      </View>
    </Modal>
  );
}

const styles = StyleSheet.create({
  backdrop: {
    flex: 1,
    backgroundColor: 'rgba(15, 23, 42, 0.5)',
    justifyContent: 'center',
    padding: 20,
  },
  card: {
    borderRadius: 16,
  },
  content: {
    gap: 12,
  },
  title: {
    fontWeight: '700',
  },
  severitySection: {
    gap: 8,
  },
  severityRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 8,
  },
  actions: {
    flexDirection: 'row',
    justifyContent: 'flex-end',
    gap: 8,
    marginTop: 4,
  },
});
