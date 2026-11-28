import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { queryKeys } from '@dojomaster/shared/queryKeys';
import type {
  ComorbidityFlagDto,
  CreateComorbidityRequest,
  StudentDetailDto,
  UpdateComorbidityRequest,
} from '@dojomaster/shared/types';
import { useAuth } from '@/providers/AuthContext';

export interface UpdateComorbidityVariables {
  flagId: string;
  payload: UpdateComorbidityRequest;
}

export function useTeacherStudentsQuery() {
  const { apiClient } = useAuth();

  return useQuery<StudentDetailDto[]>({
    queryKey: queryKeys.teacherStudents(),
    queryFn: () => apiClient.get<StudentDetailDto[]>('/api/teacher/students'),
  });
}

export function useStudentDetailQuery(studentId: string) {
  const { apiClient } = useAuth();

  return useQuery<StudentDetailDto>({
    queryKey: queryKeys.studentDetail(studentId),
    queryFn: () =>
      apiClient.get<StudentDetailDto>(`/api/students/${encodeURIComponent(studentId)}`),
    enabled: Boolean(studentId),
  });
}

export function useComorbidityMutations(studentId: string) {
  const { apiClient } = useAuth();
  const queryClient = useQueryClient();

  const invalidateRelatedQueries = async () => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: queryKeys.teacherStudents() }),
      queryClient.invalidateQueries({ queryKey: queryKeys.studentDetail(studentId) }),
    ]);
  };

  const encodedStudentId = encodeURIComponent(studentId);

  const createMutation = useMutation<ComorbidityFlagDto, Error, CreateComorbidityRequest>({
    mutationFn: (payload) =>
      apiClient.post<ComorbidityFlagDto>(
        `/api/students/${encodedStudentId}/comorbidities`,
        payload
      ),
    onSuccess: invalidateRelatedQueries,
  });

  const updateMutation = useMutation<ComorbidityFlagDto, Error, UpdateComorbidityVariables>({
    mutationFn: ({ flagId, payload }) =>
      apiClient.put<ComorbidityFlagDto>(
        `/api/students/${encodedStudentId}/comorbidities/${encodeURIComponent(flagId)}`,
        payload
      ),
    onSuccess: invalidateRelatedQueries,
  });

  const deleteMutation = useMutation<void, Error, string>({
    mutationFn: (flagId) =>
      apiClient.delete<void>(
        `/api/students/${encodedStudentId}/comorbidities/${encodeURIComponent(flagId)}`
      ),
    onSuccess: invalidateRelatedQueries,
  });

  return {
    createMutation,
    updateMutation,
    deleteMutation,
  };
}
