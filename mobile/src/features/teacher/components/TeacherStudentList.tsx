import React, { useMemo, useState } from 'react';
import { RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { Button, Card, Chip, Text, TextInput, useTheme } from 'react-native-paper';
import { useRouter, type Href } from 'expo-router';
import { ApiClientError } from '@dojomaster/shared/client';
import { translate, translateApiError } from '@dojomaster/shared/i18n';
import type { StudentDetailDto } from '@dojomaster/shared/types';
import { SeverityBadge } from '@/components/ui/SeverityBadge';
import { EmptyState, ErrorState, LoadingState } from '@/components/ui/StateViews';
import { StatusChip } from '@/components/ui/StatusChip';
import { useTeacherStudentsQuery } from '@/features/teacher/hooks/useTeacherQueries';
import {
  filterTeacherStudents,
  getHighestComorbiditySeverity,
  getStudentOpenInvoicesCount,
  getStudentOverdueCount,
} from '@/features/teacher/utils/studentFilters';
import { useAuth } from '@/providers/AuthContext';
import { useTenantTheme } from '@/providers/TenantThemeProvider';

export interface TeacherStudentListProps {
  onSelectStudent?: (studentId: string) => void;
}

function renderFinancialBadge(student: StudentDetailDto) {
  const overdueCount = getStudentOverdueCount(student);
  if (overdueCount > 0) {
    return (
      <StatusChip
        label={translate('teacher.table.overdueInvoicesCount', { count: overdueCount })}
        tone="error"
        testID={`student-financial-badge-${student.id}`}
      />
    );
  }

  const openCount = getStudentOpenInvoicesCount(student);
  if (openCount > 0) {
    return (
      <StatusChip
        label={translate('teacher.table.openInvoicesCount', { count: openCount })}
        tone="warning"
        testID={`student-financial-badge-${student.id}`}
      />
    );
  }

  return (
    <StatusChip
      label={translate('portal.upToDate')}
      tone="success"
      testID={`student-financial-badge-${student.id}`}
    />
  );
}

interface StudentRowCardProps {
  student: StudentDetailDto;
  onSelect: (studentId: string) => void;
}

function StudentRowCard({ student, onSelect }: Readonly<StudentRowCardProps>) {
  const theme = useTheme();
  const highestSeverity = getHighestComorbiditySeverity(student.comorbidityFlags);
  const activeFlags = (student.comorbidityFlags ?? []).filter((flag) => flag.isActive);

  return (
    <Card mode="outlined" style={styles.studentCard} testID={`student-card-${student.id}`}>
      <Card.Content style={styles.studentCardContent}>
        <View style={styles.studentHeaderRow}>
          <Text variant="titleMedium" style={styles.studentName}>
            {student.fullName}
          </Text>
          {renderFinancialBadge(student)}
        </View>

        {student.modalities && student.modalities.length > 0 ? (
          <View style={styles.badgesRow}>
            {student.modalities.map((modality) => (
              <Chip key={modality.id} compact mode="outlined">
                {modality.name}
              </Chip>
            ))}
          </View>
        ) : null}

        <View style={styles.badgesRow}>
          {highestSeverity ? (
            <>
              <SeverityBadge
                severity={highestSeverity}
                testID={`student-severity-badge-${student.id}`}
              />
              {activeFlags.map((flag) => (
                <Text
                  key={flag.id}
                  variant="bodySmall"
                  style={{ color: theme.colors.onSurfaceVariant }}
                >
                  {flag.title}
                </Text>
              ))}
            </>
          ) : (
            <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
              {translate('teacher.table.noComorbidity')}
            </Text>
          )}
        </View>

        <View style={styles.cardFooter}>
          <Button
            mode="outlined"
            compact
            onPress={() => onSelect(student.id)}
            testID={`button-view-student-${student.id}`}
          >
            {translate('teacher.table.viewDetails')}
          </Button>
        </View>
      </Card.Content>
    </Card>
  );
}

export function TeacherStudentList({ onSelectStudent }: Readonly<TeacherStudentListProps>) {
  const theme = useTheme();
  const router = useRouter();
  const { logout } = useAuth();
  const { branding } = useTenantTheme();
  const { data: students = [], isLoading, isRefetching, error, refetch } =
    useTeacherStudentsQuery();

  const [search, setSearch] = useState('');
  const [onlyOverdue, setOnlyOverdue] = useState(false);
  const [onlyWithComorbidities, setOnlyWithComorbidities] = useState(false);

  const filteredStudents = useMemo(
    () => filterTeacherStudents(students, { search, onlyOverdue, onlyWithComorbidities }),
    [students, search, onlyOverdue, onlyWithComorbidities]
  );

  const errorMessage = useMemo(() => {
    if (!error) {
      return null;
    }
    if (error instanceof ApiClientError) {
      return translateApiError(error.errorCode, error.apiMessage);
    }
    return translate('errors.UNKNOWN_ERROR');
  }, [error]);

  const handleSelectStudent = (studentId: string) => {
    if (onSelectStudent) {
      onSelectStudent(studentId);
      return;
    }
    router.push(`/(teacher)/student/${encodeURIComponent(studentId)}` as Href);
  };

  if (isLoading) {
    return <LoadingState message={translate('teacher.loadingStudents')} />;
  }

  if (errorMessage) {
    return <ErrorState message={errorMessage} onRetry={() => void refetch()} />;
  }

  return (
    <View style={[styles.root, { backgroundColor: theme.colors.background }]}>
      <ScrollView
        contentContainerStyle={styles.scrollContent}
        refreshControl={
          <RefreshControl
            refreshing={isRefetching}
            onRefresh={() => void refetch()}
            colors={[theme.colors.primary]}
          />
        }
      >
        <View style={styles.header}>
          <View style={styles.headerText}>
            <Text variant="labelMedium" style={{ color: theme.colors.primary }}>
              {branding?.name ?? translate('common.appName')}
            </Text>
            <Text variant="headlineSmall" style={styles.title}>
              {translate('teacher.title')}
            </Text>
            <Text variant="bodySmall" style={{ color: theme.colors.onSurfaceVariant }}>
              {translate('teacher.subtitle')}
            </Text>
          </View>
          <Button mode="text" compact onPress={() => void logout()} testID="button-logout">
            {translate('common.logout')}
          </Button>
        </View>

        <View style={styles.filtersSection}>
          <TextInput
            mode="outlined"
            placeholder={translate('common.search')}
            value={search}
            onChangeText={setSearch}
            left={<TextInput.Icon icon="magnify" />}
            testID="teacher-search-input"
          />

          <View style={styles.filterChipsRow}>
            <Chip
              selected={onlyOverdue}
              mode={onlyOverdue ? 'flat' : 'outlined'}
              onPress={() => setOnlyOverdue((prev) => !prev)}
              testID="filter-chip-overdue"
            >
              {translate('teacher.filters.financialOverdue')}
            </Chip>
            <Chip
              selected={onlyWithComorbidities}
              mode={onlyWithComorbidities ? 'flat' : 'outlined'}
              onPress={() => setOnlyWithComorbidities((prev) => !prev)}
              testID="filter-chip-comorbidity"
            >
              {translate('teacher.filters.withComorbidity')}
            </Chip>
          </View>
        </View>

        {filteredStudents.length === 0 ? (
          <EmptyState title={translate('teacher.emptyStudents')} />
        ) : (
          <View style={styles.list}>
            {filteredStudents.map((student) => (
              <StudentRowCard
                key={student.id}
                student={student}
                onSelect={handleSelectStudent}
              />
            ))}
          </View>
        )}
      </ScrollView>
    </View>
  );
}

const styles = StyleSheet.create({
  root: {
    flex: 1,
  },
  scrollContent: {
    padding: 16,
    gap: 16,
    paddingBottom: 48,
  },
  header: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'flex-start',
    gap: 8,
  },
  headerText: {
    flex: 1,
    gap: 2,
  },
  title: {
    fontWeight: '700',
  },
  filtersSection: {
    gap: 10,
  },
  filterChipsRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 8,
  },
  list: {
    gap: 12,
  },
  studentCard: {
    borderRadius: 12,
  },
  studentCardContent: {
    gap: 10,
  },
  studentHeaderRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    flexWrap: 'wrap',
    gap: 8,
  },
  studentName: {
    fontWeight: '700',
    flex: 1,
  },
  badgesRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    alignItems: 'center',
    gap: 8,
  },
  cardFooter: {
    flexDirection: 'row',
    justifyContent: 'flex-end',
  },
});
