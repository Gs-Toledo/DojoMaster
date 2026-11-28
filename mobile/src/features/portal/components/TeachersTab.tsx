import React from 'react';
import { StyleSheet, View } from 'react-native';
import { Card, Chip, Text, useTheme } from 'react-native-paper';
import { translate } from '@dojomaster/shared/i18n';
import type { MemberProfileDto, StudentTeacherSummaryDto } from '@dojomaster/shared/types';
import { EmptyState } from '@/components/ui/StateViews';

export interface TeachersTabProps {
  profile: MemberProfileDto;
}

interface TeacherCardProps {
  teacher: StudentTeacherSummaryDto;
}

function TeacherCard({ teacher }: Readonly<TeacherCardProps>) {
  const theme = useTheme();

  return (
    <Card mode="outlined" style={styles.card} testID={`teacher-card-${teacher.id}`}>
      <Card.Content style={styles.cardContent}>
        <Text variant="titleMedium" style={styles.teacherName}>
          {teacher.fullName}
        </Text>

        {teacher.email ? (
          <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
            {translate('portal.teachers.emailLabel')}: {teacher.email}
          </Text>
        ) : null}

        {teacher.phoneWhatsapp ? (
          <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
            {translate('portal.teachers.whatsappLabel')}: {teacher.phoneWhatsapp}
          </Text>
        ) : null}

        {teacher.modalities && teacher.modalities.length > 0 ? (
          <View style={styles.modalitiesBlock}>
            <Text variant="labelSmall" style={{ color: theme.colors.onSurfaceVariant }}>
              {translate('portal.teachers.modalitiesLabel')}
            </Text>
            <View style={styles.chipsRow}>
              {teacher.modalities.map((mod) => (
                <Chip key={mod.id} compact mode="outlined">
                  {mod.name}
                </Chip>
              ))}
            </View>
          </View>
        ) : null}
      </Card.Content>
    </Card>
  );
}

export function TeachersTab({ profile }: Readonly<TeachersTabProps>) {
  const teachers = profile.teachers ?? [];

  return (
    <View style={styles.container} testID="teachers-tab">
      <Text variant="titleMedium" style={styles.sectionTitle}>
        {translate('portal.teachers.title')}
      </Text>

      {teachers.length === 0 ? (
        <EmptyState title={translate('portal.teachers.empty')} testID="empty-teachers" />
      ) : (
        <View style={styles.list}>
          {teachers.map((teacher) => (
            <TeacherCard key={teacher.id} teacher={teacher} />
          ))}
        </View>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    gap: 12,
  },
  sectionTitle: {
    fontWeight: '700',
  },
  list: {
    gap: 10,
  },
  card: {
    borderRadius: 12,
  },
  cardContent: {
    gap: 6,
  },
  teacherName: {
    fontWeight: '700',
  },
  modalitiesBlock: {
    gap: 6,
    marginTop: 4,
  },
  chipsRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 6,
  },
});
