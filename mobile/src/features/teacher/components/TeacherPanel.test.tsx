import React from 'react';
import { fireEvent, render, waitFor } from '@testing-library/react-native';
import { QueryClient } from '@tanstack/react-query';
import { ApiClient, createMemoryTokenStorage } from '@dojomaster/shared/client';
import { queryKeys } from '@dojomaster/shared/queryKeys';
import type {
  ComorbidityFlagDto,
  CurrentUserDto,
  StudentDetailDto,
} from '@dojomaster/shared/types';
import {
  filterTeacherStudents,
  getHighestComorbiditySeverity,
} from '@/features/teacher/utils/studentFilters';
import { AuthProvider } from '@/providers/AuthContext';
import { QueryProvider } from '@/providers/QueryProvider';
import { TenantThemeProvider } from '@/providers/TenantThemeProvider';
import { TeacherStudentDetail } from './TeacherStudentDetail';
import { TeacherStudentList } from './TeacherStudentList';

function createJsonResponse(body: unknown, status = 200): Response {
  return {
    ok: status >= 200 && status < 300,
    status,
    statusText: status >= 200 && status < 300 ? 'OK' : 'Error',
    headers: new Headers({ 'content-type': 'application/json' }),
    json: async () => body,
    text: async () => JSON.stringify(body),
  } as unknown as Response;
}

const TEACHER_USER: CurrentUserDto = {
  id: 'teacher-user-1',
  academyId: 'acad-1',
  email: 'sensei@bushido.com',
  cpf: '55566677788',
  role: 'Teacher',
};

function createBaseStudent(overrides: Partial<StudentDetailDto> & { id: string; fullName: string }): StudentDetailDto {
  return {
    academyId: 'acad-1',
    userId: null,
    guardianUserId: null,
    cpf: '12345678901',
    birthDate: '2000-05-10',
    sex: 'M',
    avatarUrl: null,
    resolvedAvatarUrl: '/avatars/adult-m.png',
    addressJson: null,
    email: `${overrides.id}@bushido.com`,
    phone: '(21) 99999-0000',
    enrollmentDate: '2025-01-10',
    planType: 'Mensal',
    paymentMethod: 'Pix',
    otherModalityName: null,
    status: 'Active',
    medicalCertificateStatus: 'Approved',
    medicalCertificateUrl: null,
    medicalCertificateValidUntil: null,
    legacyPaperSigned: false,
    waiverAcceptedAtUtc: '2025-01-10T10:00:00Z',
    waiverIp: '127.0.0.1',
    waiverStudentSignatureUrl: null,
    waiverGuardianSignatureUrl: null,
    lgpdConsentAcceptedAtUtc: '2025-01-10T10:00:00Z',
    lgpdConsentVersion: '1.0',
    latestParq: null,
    modalityIds: ['mod-1'],
    teacherIds: ['teacher-1'],
    modalities: [{ id: 'mod-1', name: 'Jiu-Jitsu' }],
    teachers: [],
    comorbidityFlags: [],
    invoices: [],
    openInvoices: [],
    isUpToDate: true,
    openInvoicesCount: 0,
    overdueInvoicesCount: 0,
    ...overrides,
  };
}

function createFixtureStudents(): StudentDetailDto[] {
  return [
    createBaseStudent({
      id: 'student-1',
      fullName: 'Ana Costa',
      isUpToDate: false,
      openInvoicesCount: 2,
      overdueInvoicesCount: 2,
      comorbidityFlags: [
        {
          id: 'flag-1',
          studentId: 'student-1',
          createdByUserId: 'teacher-user-1',
          title: 'Asma severa',
          description: 'Usar inalador antes do treino.',
          severity: 'Critical',
          isActive: true,
          createdAtUtc: '2025-02-01T10:00:00Z',
        },
        {
          id: 'flag-2',
          studentId: 'student-1',
          createdByUserId: 'teacher-user-1',
          title: 'Joelho sensível',
          description: null,
          severity: 'Info',
          isActive: true,
          createdAtUtc: '2025-02-02T10:00:00Z',
        },
      ],
    }),
    createBaseStudent({
      id: 'student-2',
      fullName: 'Bruno Alves',
      isUpToDate: false,
      openInvoicesCount: 1,
      overdueInvoicesCount: 1,
      modalities: [{ id: 'mod-2', name: 'Judô' }],
      comorbidityFlags: [],
    }),
    createBaseStudent({
      id: 'student-3',
      fullName: 'Carla Dias',
      isUpToDate: true,
      openInvoicesCount: 0,
      overdueInvoicesCount: 0,
      comorbidityFlags: [
        {
          id: 'flag-3',
          studentId: 'student-3',
          createdByUserId: 'teacher-user-1',
          title: 'Hipertensão leve',
          description: 'Monitorar ritmo cardíaco.',
          severity: 'Attention',
          isActive: true,
          createdAtUtc: '2025-02-03T10:00:00Z',
        },
      ],
    }),
  ];
}

function renderWithProviders(
  ui: React.ReactElement,
  fetchImpl: typeof fetch,
  queryClient?: QueryClient
) {
  const clientQuery =
    queryClient ??
    new QueryClient({
      defaultOptions: {
        queries: { retry: false, gcTime: 0 },
        mutations: { retry: false, gcTime: 0 },
      },
    });

  const tokenStorage = createMemoryTokenStorage({
    accessToken: 'jwt-teacher-token',
    refreshToken: 'jwt-teacher-refresh',
  });

  const apiClient = new ApiClient({
    baseUrl: 'http://localhost:5000',
    tokenStorage,
    fetchImpl,
  });

  return {
    queryClient: clientQuery,
    ...render(
      <QueryProvider client={clientQuery}>
        <TenantThemeProvider client={apiClient}>
          <AuthProvider client={apiClient}>{ui}</AuthProvider>
        </TenantThemeProvider>
      </QueryProvider>
    ),
  };
}

describe('studentFilters utilities', () => {
  it('computes highest active comorbidity severity ignoring inactive flags', () => {
    const flags: ComorbidityFlagDto[] = [
      {
        id: 'f1',
        studentId: 's1',
        createdByUserId: 'u1',
        title: 'Antigo',
        description: null,
        severity: 'Critical',
        isActive: false,
        createdAtUtc: '2025-01-01T00:00:00Z',
      },
      {
        id: 'f2',
        studentId: 's1',
        createdByUserId: 'u1',
        title: 'Atual',
        description: null,
        severity: 'Attention',
        isActive: true,
        createdAtUtc: '2025-01-02T00:00:00Z',
      },
    ];

    expect(getHighestComorbiditySeverity(flags)).toBe('Attention');
    expect(getHighestComorbiditySeverity([])).toBeNull();
  });

  it('filters students by search, overdue, and comorbidity combined', () => {
    const students = createFixtureStudents();
    const result = filterTeacherStudents(students, {
      search: 'ana',
      onlyOverdue: true,
      onlyWithComorbidities: true,
    });

    expect(result.map((s) => s.id)).toEqual(['student-1']);
  });
});

describe('TeacherPanel', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('renders students with overdue and comorbidity severity badges', async () => {
    const students = createFixtureStudents();
    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input) => {
        const url = String(input);
        if (url.endsWith('/api/auth/me')) {
          return createJsonResponse(TEACHER_USER);
        }
        if (url.endsWith('/api/teacher/students')) {
          return createJsonResponse(students);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Unexpected' }, 404);
      }
    );

    const { getByTestId, getByText } = renderWithProviders(<TeacherStudentList />, fetchMock);

    await waitFor(() => {
      expect(getByTestId('student-card-student-1')).toBeTruthy();
      expect(getByTestId('student-card-student-2')).toBeTruthy();
      expect(getByTestId('student-card-student-3')).toBeTruthy();
    });

    expect(getByTestId('student-financial-badge-student-1')).toBeTruthy();
    expect(getByText('2 em atraso')).toBeTruthy();
    expect(getByTestId('student-severity-badge-student-1')).toBeTruthy();
    expect(getByText('Crítica')).toBeTruthy();
    expect(getByTestId('student-severity-badge-student-3')).toBeTruthy();
    expect(getByText('Atenção')).toBeTruthy();
    expect(getByText('Em dia')).toBeTruthy();
  });

  it('filters by search overdue and comorbidity chips combined', async () => {
    const students = createFixtureStudents();
    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input) => {
        const url = String(input);
        if (url.endsWith('/api/auth/me')) {
          return createJsonResponse(TEACHER_USER);
        }
        if (url.endsWith('/api/teacher/students')) {
          return createJsonResponse(students);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Unexpected' }, 404);
      }
    );

    const { getByTestId, queryByTestId } = renderWithProviders(<TeacherStudentList />, fetchMock);

    await waitFor(() => {
      expect(getByTestId('student-card-student-1')).toBeTruthy();
      expect(getByTestId('student-card-student-2')).toBeTruthy();
      expect(getByTestId('student-card-student-3')).toBeTruthy();
    });

    fireEvent.press(getByTestId('filter-chip-overdue'));
    expect(getByTestId('student-card-student-1')).toBeTruthy();
    expect(getByTestId('student-card-student-2')).toBeTruthy();
    expect(queryByTestId('student-card-student-3')).toBeNull();

    fireEvent.press(getByTestId('filter-chip-comorbidity'));
    expect(getByTestId('student-card-student-1')).toBeTruthy();
    expect(queryByTestId('student-card-student-2')).toBeNull();
    expect(queryByTestId('student-card-student-3')).toBeNull();

    fireEvent.changeText(getByTestId('teacher-search-input'), 'Bruno');
    expect(queryByTestId('student-card-student-1')).toBeNull();
    expect(getByTestId('empty-state')).toBeTruthy();

    fireEvent.changeText(getByTestId('teacher-search-input'), 'Ana');
    expect(getByTestId('student-card-student-1')).toBeTruthy();
  });

  it('creates updates and deletes comorbidity and invalidates queries', async () => {
    let flags: ComorbidityFlagDto[] = [];
    const createdPayloads: unknown[] = [];
    const updatedPayloads: unknown[] = [];
    const deletedIds: string[] = [];

    const fetchMock = jest.fn<ReturnType<typeof fetch>, Parameters<typeof fetch>>(
      async (input, init) => {
        const url = String(input);
        const method = init?.method ?? 'GET';

        if (url.endsWith('/api/auth/me')) {
          return createJsonResponse(TEACHER_USER);
        }
        if (url.endsWith('/api/students/student-1') && method === 'GET') {
          return createJsonResponse(
            createBaseStudent({
              id: 'student-1',
              fullName: 'Ana Costa',
              comorbidityFlags: flags,
            })
          );
        }
        if (url.endsWith('/api/students/student-1/comorbidities') && method === 'POST') {
          const payload = JSON.parse(String(init?.body)) as {
            title: string;
            description: string | null;
            severity: string;
          };
          createdPayloads.push(payload);
          const created: ComorbidityFlagDto = {
            id: 'flag-created-1',
            studentId: 'student-1',
            createdByUserId: TEACHER_USER.id,
            title: payload.title,
            description: payload.description,
            severity: payload.severity,
            isActive: true,
            createdAtUtc: '2025-03-01T10:00:00Z',
          };
          flags = [...flags, created];
          return createJsonResponse(created, 201);
        }
        if (
          url.endsWith('/api/students/student-1/comorbidities/flag-created-1') &&
          method === 'PUT'
        ) {
          const payload = JSON.parse(String(init?.body)) as {
            title: string;
            description: string | null;
            severity: string;
            isActive: boolean;
          };
          updatedPayloads.push(payload);
          const updated: ComorbidityFlagDto = {
            id: 'flag-created-1',
            studentId: 'student-1',
            createdByUserId: TEACHER_USER.id,
            title: payload.title,
            description: payload.description,
            severity: payload.severity,
            isActive: payload.isActive,
            createdAtUtc: '2025-03-01T10:00:00Z',
          };
          flags = flags.map((f) => (f.id === 'flag-created-1' ? updated : f));
          return createJsonResponse(updated, 200);
        }
        if (
          url.endsWith('/api/students/student-1/comorbidities/flag-created-1') &&
          method === 'DELETE'
        ) {
          deletedIds.push('flag-created-1');
          flags = flags.filter((f) => f.id !== 'flag-created-1');
          return createJsonResponse(undefined, 204);
        }
        return createJsonResponse({ errorCode: 'UNKNOWN_ERROR', message: 'Unexpected' }, 404);
      }
    );

    const queryClient = new QueryClient({
      defaultOptions: {
        queries: { retry: false, gcTime: 0 },
        mutations: { retry: false, gcTime: 0 },
      },
    });
    const invalidateSpy = jest.spyOn(queryClient, 'invalidateQueries');

    const { getByTestId, queryByTestId, getByText } = renderWithProviders(
      <TeacherStudentDetail studentId="student-1" />,
      fetchMock,
      queryClient
    );

    await waitFor(() => {
      expect(getByTestId('button-add-comorbidity')).toBeTruthy();
    });

    // 1. Create comorbidity
    fireEvent.press(getByTestId('button-add-comorbidity'));
    fireEvent.changeText(getByTestId('input-comorbidity-title'), 'Lesão no ombro');
    fireEvent.changeText(getByTestId('input-comorbidity-description'), 'Evitar quedas bruscas');
    fireEvent.press(getByTestId('severity-option-Critical'));
    fireEvent.press(getByTestId('button-save-comorbidity'));

    await waitFor(() => {
      expect(createdPayloads).toEqual([
        {
          title: 'Lesão no ombro',
          description: 'Evitar quedas bruscas',
          severity: 'Critical',
        },
      ]);
      expect(getByTestId('comorbidity-item-flag-created-1')).toBeTruthy();
      expect(getByText('Lesão no ombro')).toBeTruthy();
    });

    expect(invalidateSpy).toHaveBeenCalledWith({ queryKey: queryKeys.teacherStudents() });
    expect(invalidateSpy).toHaveBeenCalledWith({
      queryKey: queryKeys.studentDetail('student-1'),
    });

    // 2. Update comorbidity
    invalidateSpy.mockClear();
    fireEvent.press(getByTestId('button-edit-comorbidity-flag-created-1'));
    fireEvent.changeText(getByTestId('input-comorbidity-title'), 'Lesão no ombro (recuperando)');
    fireEvent.press(getByTestId('severity-option-Attention'));
    fireEvent.press(getByTestId('button-save-comorbidity'));

    await waitFor(() => {
      expect(updatedPayloads).toEqual([
        {
          title: 'Lesão no ombro (recuperando)',
          description: 'Evitar quedas bruscas',
          severity: 'Attention',
          isActive: true,
        },
      ]);
      expect(getByText('Lesão no ombro (recuperando)')).toBeTruthy();
    });

    expect(invalidateSpy).toHaveBeenCalledWith({ queryKey: queryKeys.teacherStudents() });
    expect(invalidateSpy).toHaveBeenCalledWith({
      queryKey: queryKeys.studentDetail('student-1'),
    });

    // 3. Delete comorbidity
    invalidateSpy.mockClear();
    fireEvent.press(getByTestId('button-delete-comorbidity-flag-created-1'));

    await waitFor(() => {
      expect(deletedIds).toEqual(['flag-created-1']);
      expect(queryByTestId('comorbidity-item-flag-created-1')).toBeNull();
    });

    expect(invalidateSpy).toHaveBeenCalledWith({ queryKey: queryKeys.teacherStudents() });
    expect(invalidateSpy).toHaveBeenCalledWith({
      queryKey: queryKeys.studentDetail('student-1'),
    });
  });
});
