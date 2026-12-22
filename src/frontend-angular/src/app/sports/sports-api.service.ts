import { inject, Injectable } from '@angular/core'
import { from, switchMap, type Observable } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { LIBRARY_IMAGE, reduceImage } from '@/app/shared/image-reduction'
import type {
  ChallengeReportDto, DailyChallengeDto, DailyChallengeRequest, ExerciseCompletionDto, ExerciseDto, ExerciseLogRequest, ExerciseProgressDto, ExerciseRequest, ExerciseWeekSetsDto, ExerciseProposalDto,
  CreatedImportTokenDto, GarminStatusDto, ImportTokenDto, RoutineReportDto, RoutineRequest, SessionAftermathRequest, SessionLoadRequest, SessionWodRequest, SportCatalog,
  RunningStopDto, RunningStopReason, SportGuidelinesDto, SportSessionDto, SportStandingDto, Vo2MaxDto, SportSessionRequest,
  SportTemplateDto, SportTemplateRequest, WeekReportDto, WeeklyGoalDto, WeeklyGoalRequest,
} from './sports.models'

const id = (value: string) => encodeURIComponent(value)

/** Every HTTP call of the Sport screens. Without a profile, the API uses the household's main profile. */
@Injectable({ providedIn: 'root' })
export class SportsApiService {
  private readonly api = inject(LifeosApiService)

  catalog(): Observable<SportCatalog> { return this.api.get<SportCatalog>('/sport/catalog') }

  templates(): Observable<SportTemplateDto[]> { return this.api.get<SportTemplateDto[]>('/sport/templates') }
  createTemplate(request: SportTemplateRequest): Observable<SportTemplateDto> { return this.api.post<SportTemplateDto>('/sport/templates', request) }
  updateTemplate(templateId: string, request: SportTemplateRequest): Observable<SportTemplateDto> {
    return this.api.put<SportTemplateDto>(`/sport/templates/${id(templateId)}`, request)
  }
  archiveTemplate(templateId: string): Observable<void> { return this.api.delete(`/sport/templates/${id(templateId)}`) }

  session(sessionId: string): Observable<SportSessionDto> { return this.api.get<SportSessionDto>(`/sport/sessions/${id(sessionId)}`) }
  sessions(from: string, to: string): Observable<SportSessionDto[]> { return this.api.get<SportSessionDto[]>('/sport/sessions', { from, to }) }
  vo2max(from: string, to: string): Observable<Vo2MaxDto[]> { return this.api.get<Vo2MaxDto[]>('/sport/vo2max', { from, to }) }

  garmin(): Observable<GarminStatusDto> { return this.api.get<GarminStatusDto>('/account/garmin') }
  requestGarminSync(): Observable<GarminStatusDto> { return this.api.post<GarminStatusDto>('/account/garmin/sync', {}) }
  reconnectGarmin(): Observable<GarminStatusDto> { return this.api.post<GarminStatusDto>('/account/garmin/reconnect', {}) }
  sendGarminCode(code: string): Observable<GarminStatusDto> { return this.api.post<GarminStatusDto>('/account/garmin/code', { code }) }
  importTokens(): Observable<ImportTokenDto[]> { return this.api.get<ImportTokenDto[]>('/account/import-tokens') }
  createImportToken(): Observable<CreatedImportTokenDto> { return this.api.post<CreatedImportTokenDto>('/account/import-tokens', { name: 'garmin-sync' }) }
  revokeImportToken(tokenId: string): Observable<void> { return this.api.delete(`/account/import-tokens/${id(tokenId)}`) }

  createSession(request: SportSessionRequest): Observable<SportSessionDto> { return this.api.post<SportSessionDto>('/sport/sessions', request) }
  updateSession(sessionId: string, request: SportSessionRequest): Observable<SportSessionDto> {
    return this.api.put<SportSessionDto>(`/sport/sessions/${id(sessionId)}`, request)
  }
  deleteSession(sessionId: string): Observable<void> { return this.api.delete(`/sport/sessions/${id(sessionId)}`) }
  setSessionNotes(sessionId: string, notes: string): Observable<SportSessionDto> {
    return this.api.put<SportSessionDto>(`/sport/sessions/${id(sessionId)}/notes`, { notes })
  }
  /** Reduces the picture, then adds it to the session (6 at most); returns the session with its photos. */
  addSessionPhoto(sessionId: string, file: File): Observable<SportSessionDto> {
    return from(reduceImage(file, LIBRARY_IMAGE)).pipe(switchMap(image => {
      const form = new FormData()
      form.append('image', image)
      return this.api.post<SportSessionDto>(`/sport/sessions/${id(sessionId)}/photos`, form)
    }))
  }
  removeSessionPhoto(sessionId: string, photoId: string): Observable<SportSessionDto> {
    return this.api.delete<SportSessionDto>(`/sport/sessions/${id(sessionId)}/photos/${id(photoId)}`)
  }
  /** Replaces every line of loads and results. */
  setSessionLoads(sessionId: string, loads: SessionLoadRequest[]): Observable<SportSessionDto> {
    return this.api.put<SportSessionDto>(`/sport/sessions/${id(sessionId)}/loads`, { loads })
  }
  /** Writes the WOD of a session with its movements (ADR 0040). */
  setSessionWod(sessionId: string, request: SessionWodRequest): Observable<SportSessionDto> {
    return this.api.put<SportSessionDto>(`/sport/sessions/${id(sessionId)}/wod`, request)
  }
  clearSessionWod(sessionId: string): Observable<SportSessionDto> {
    return this.api.delete<SportSessionDto>(`/sport/sessions/${id(sessionId)}/wod`)
  }
  setSessionAftermath(sessionId: string, request: SessionAftermathRequest): Observable<SportSessionDto> {
    return this.api.put<SportSessionDto>(`/sport/sessions/${id(sessionId)}/aftermath`, request)
  }
  clearSessionAftermath(sessionId: string): Observable<SportSessionDto> {
    return this.api.delete<SportSessionDto>(`/sport/sessions/${id(sessionId)}/aftermath`)
  }

  standing(): Observable<SportStandingDto> { return this.api.get<SportStandingDto>('/sport/standing') }
  /** Notes why a stop happened, or clears it; `lastRunOn` names the stop (ADR 0045). */
  setStopReason(lastRunOn: string, reason: RunningStopReason | null): Observable<RunningStopDto> {
    const path = `/sport/standing/stops/${id(lastRunOn)}`
    return reason ? this.api.put<RunningStopDto>(path, { reason }) : this.api.delete<RunningStopDto>(path)
  }

  guidelines(): Observable<SportGuidelinesDto> { return this.api.get<SportGuidelinesDto>('/sport/guidelines') }
  saveGuidelines(text: string): Observable<SportGuidelinesDto> { return this.api.put<SportGuidelinesDto>('/sport/guidelines', { text }) }

  /** Week reports, oldest first, ending with the current week. */
  weeks(count: number): Observable<WeekReportDto[]> { return this.api.get<WeekReportDto[]>('/sport/weeks', { count }) }

  goals(): Observable<WeeklyGoalDto[]> { return this.api.get<WeeklyGoalDto[]>('/sport/goals') }
  createGoal(request: WeeklyGoalRequest): Observable<WeeklyGoalDto> { return this.api.post<WeeklyGoalDto>('/sport/goals', request) }
  /** Changes the target from the current week; past weeks keep the goal they had. */
  updateGoal(goalId: string, request: WeeklyGoalRequest): Observable<WeeklyGoalDto> {
    return this.api.put<WeeklyGoalDto>(`/sport/goals/${id(goalId)}`, request)
  }
  stopGoal(goalId: string): Observable<void> { return this.api.delete(`/sport/goals/${id(goalId)}`) }

  challenges(calendarWeeks = 1, includeStopped = false): Observable<ChallengeReportDto[]> {
    return this.api.get<ChallengeReportDto[]>('/sport/challenges', { calendarWeeks, includeStopped })
  }
  createChallenge(request: DailyChallengeRequest): Observable<DailyChallengeDto> {
    return this.api.post<DailyChallengeDto>('/sport/challenges', request)
  }
  updateChallenge(challengeId: string, request: DailyChallengeRequest): Observable<DailyChallengeDto> {
    return this.api.put<DailyChallengeDto>(`/sport/challenges/${id(challengeId)}`, request)
  }
  stopChallenge(challengeId: string): Observable<void> { return this.api.delete(`/sport/challenges/${id(challengeId)}`) }
  setChallengeLevels(challengeId: string, levels: number[]): Observable<ChallengeReportDto> {
    return this.api.put<ChallengeReportDto>(`/sport/challenges/${id(challengeId)}/levels`, { levels })
  }
  changeChallengeLevel(challengeId: string, target: number): Observable<ChallengeReportDto> {
    return this.api.put<ChallengeReportDto>(`/sport/challenges/${id(challengeId)}/level`, { target })
  }
  keepChallengeLevel(challengeId: string): Observable<ChallengeReportDto> {
    return this.api.post<ChallengeReportDto>(`/sport/challenges/${id(challengeId)}/keep-level`, {})
  }
  pauseChallenges(): Observable<void> { return this.api.put<void>('/sport/challenge-pause', {}) }
  resumeChallenges(): Observable<void> { return this.api.delete('/sport/challenge-pause') }
  addEntry(challengeId: string, quantity: number): Observable<ChallengeReportDto> {
    return this.api.post<ChallengeReportDto>(`/sport/challenges/${id(challengeId)}/entries`, { quantity })
  }
  removeEntry(challengeId: string, entryId: string): Observable<ChallengeReportDto> {
    return this.api.delete<ChallengeReportDto>(`/sport/challenges/${id(challengeId)}/entries/${id(entryId)}`)
  }

  /** The household's own exercises and the shared ones it uses; with `all`, every shared exercise too (ADR 0028). */
  exercises(includeArchived = false, all = false): Observable<ExerciseDto[]> {
    return this.api.get<ExerciseDto[]>('/sport/exercises', all ? { includeArchived, all } : { includeArchived })
  }
  exercise(exerciseId: string): Observable<ExerciseDto> { return this.api.get<ExerciseDto>(`/sport/exercises/${id(exerciseId)}`) }
  createExercise(request: ExerciseRequest): Observable<ExerciseDto> { return this.api.post<ExerciseDto>('/sport/exercises', request) }
  updateExercise(exerciseId: string, request: ExerciseRequest): Observable<ExerciseDto> {
    return this.api.put<ExerciseDto>(`/sport/exercises/${id(exerciseId)}`, request)
  }
  archiveExercise(exerciseId: string): Observable<void> { return this.api.delete(`/sport/exercises/${id(exerciseId)}`) }
  /** Reduces the picture, then adds it at the end of the exercise's photos; returns the updated exercise. */
  addExercisePhoto(exerciseId: string, file: File, caption = ''): Observable<ExerciseDto> {
    return from(reduceImage(file, LIBRARY_IMAGE)).pipe(switchMap(image => {
      const form = new FormData()
      form.append('image', image)
      form.append('caption', caption)
      return this.api.post<ExerciseDto>(`/sport/exercises/${id(exerciseId)}/photos`, form)
    }))
  }
  removeExercisePhoto(exerciseId: string, photoId: string): Observable<ExerciseDto> {
    return this.api.delete<ExerciseDto>(`/sport/exercises/${id(exerciseId)}/photos/${id(photoId)}`)
  }
  captionExercisePhoto(exerciseId: string, photoId: string, caption: string | null): Observable<ExerciseDto> {
    return this.api.put<ExerciseDto>(`/sport/exercises/${id(exerciseId)}/photos/${id(photoId)}`, { caption })
  }
  reorderExercisePhotos(exerciseId: string, photoIds: string[]): Observable<ExerciseDto> {
    return this.api.put<ExerciseDto>(`/sport/exercises/${id(exerciseId)}/photos/order`, { photoIds })
  }
  setExerciseFavorite(exerciseId: string, favorite: boolean): Observable<unknown> {
    const path = `/sport/exercises/${id(exerciseId)}/favorite`
    return favorite ? this.api.put<unknown>(path, {}) : this.api.delete(path)
  }
  /** Claude's proposals waiting for an answer (ADR 0028). */
  exerciseProposals(): Observable<ExerciseProposalDto[]> { return this.api.get<ExerciseProposalDto[]>('/sport/proposals') }
  /** Creates the routine or adds the exercises to it; returns the routine. */
  acceptExerciseProposal(proposalId: string): Observable<RoutineReportDto> {
    return this.api.post<RoutineReportDto>(`/sport/proposals/${id(proposalId)}/accept`, {})
  }
  refuseExerciseProposal(proposalId: string): Observable<void> { return this.api.delete(`/sport/proposals/${id(proposalId)}`) }
  /** Sets done by the main profile over the last 7 days, per exercise (ADR 0028). */
  exerciseWeek(): Observable<ExerciseWeekSetsDto[]> { return this.api.get<ExerciseWeekSetsDto[]>('/sport/exercises/week') }
  logExercise(exerciseId: string, request: ExerciseLogRequest): Observable<ExerciseCompletionDto> {
    return this.api.post<ExerciseCompletionDto>(`/sport/exercises/${id(exerciseId)}/logs`, request)
  }
  deleteExerciseLog(exerciseId: string, completionId: string): Observable<void> {
    return this.api.delete(`/sport/exercises/${id(exerciseId)}/logs/${id(completionId)}`)
  }
  exerciseProgress(exerciseId: string, weeks = 12): Observable<ExerciseProgressDto> {
    return this.api.get<ExerciseProgressDto>(`/sport/exercises/${id(exerciseId)}/progress`, { weeks })
  }

  routines(calendarWeeks = 1): Observable<RoutineReportDto[]> {
    return this.api.get<RoutineReportDto[]>('/sport/routines', { calendarWeeks })
  }
  createRoutine(request: RoutineRequest): Observable<RoutineReportDto> { return this.api.post<RoutineReportDto>('/sport/routines', request) }
  updateRoutine(routineId: string, request: RoutineRequest): Observable<RoutineReportDto> {
    return this.api.put<RoutineReportDto>(`/sport/routines/${id(routineId)}`, request)
  }
  /** Deletes the routine with its passes; the exercises done stay in their history. */
  deleteRoutine(routineId: string): Observable<void> { return this.api.delete(`/sport/routines/${id(routineId)}`) }
  /** Opens a pass for today; refused while another pass of the day is unfinished. */
  startSession(routineId: string): Observable<RoutineReportDto> {
    return this.api.post<RoutineReportDto>(`/sport/routines/${id(routineId)}/sessions`, { date: null })
  }
  /** Sets done for an exercise in a pass, with the target's value and load; 0 unticks it. */
  setSets(routineId: string, sessionId: string, exerciseId: string, setsDone: number): Observable<RoutineReportDto> {
    return this.api.put<RoutineReportDto>(`/sport/routines/${id(routineId)}/sessions/${id(sessionId)}/exercises/${id(exerciseId)}`, { setsDone })
  }
  /** Notes, changes or clears (null) the comment of a pass. */
  setComment(routineId: string, sessionId: string, comment: string | null): Observable<RoutineReportDto> {
    return this.api.put<RoutineReportDto>(`/sport/routines/${id(routineId)}/sessions/${id(sessionId)}/comment`, { comment })
  }
  deletePass(routineId: string, sessionId: string): Observable<RoutineReportDto> {
    return this.api.delete<RoutineReportDto>(`/sport/routines/${id(routineId)}/sessions/${id(sessionId)}`)
  }
}
