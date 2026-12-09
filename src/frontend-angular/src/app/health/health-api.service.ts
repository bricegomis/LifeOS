import { inject, Injectable } from '@angular/core'
import { from, switchMap, type Observable } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { LIBRARY_IMAGE, RECEIPT_PHOTO, reduceImage } from '@/app/shared/image-reduction'
import type {
  AnalysisDto, AnalysisRequest, AppointmentDto, AppointmentListDto, AppointmentRequest, HealthDocumentDto, HealthDocumentRequest, MarkerDto, MarkerListDto, MarkerRequest, MarkerSettingsRequest, MeasureTypeDto, GeneticVariantDto, GeneticVariantRequest, GenotypeDto, GenotypeLookupDto, MeasureTypeRequest,
  CheckinRequest, WellnessDto, SupplementDto, SupplementListDto, SupplementRequest, SymptomDayDto, SymptomEntryDto, SymptomEntryRequest, SymptomJournalDto, SymptomKind, SymptomTypeDto,
} from './health.models'

const id = (value: string) => encodeURIComponent(value)

/** Every HTTP call of the Health screens. The API only ever returns the caller's own health data. */
@Injectable({ providedIn: 'root' })
export class HealthApiService {
  private readonly api = inject(LifeosApiService)

  /** Sleep and recovery imported from Garmin, oldest day first. */
  wellness(from: string, to: string): Observable<WellnessDto[]> { return this.api.get<WellnessDto[]>('/health/wellness', { from, to }) }

  supplements(includeStopped = false): Observable<SupplementListDto> { return this.api.get<SupplementListDto>('/health/supplements', { includeStopped }) }
  supplement(supplementId: string): Observable<SupplementDto> { return this.api.get<SupplementDto>(`/health/supplements/${id(supplementId)}`) }
  createSupplement(request: SupplementRequest): Observable<SupplementDto> { return this.api.post<SupplementDto>('/health/supplements', request) }
  updateSupplement(supplementId: string, request: SupplementRequest): Observable<SupplementDto> {
    return this.api.put<SupplementDto>(`/health/supplements/${id(supplementId)}`, request)
  }
  /** Ticks (or unticks) a day; today when `day` is null. */
  setTaken(supplementId: string, taken: boolean, day: string | null = null): Observable<SupplementDto> {
    return this.api.post<SupplementDto>(`/health/supplements/${id(supplementId)}/intakes`, { day, taken })
  }
  stopSupplement(supplementId: string): Observable<SupplementDto> { return this.api.post<SupplementDto>(`/health/supplements/${id(supplementId)}/stop`, {}) }
  resumeSupplement(supplementId: string): Observable<SupplementDto> { return this.api.post<SupplementDto>(`/health/supplements/${id(supplementId)}/resume`, {}) }
  uploadSupplementImage(supplementId: string, file: File): Observable<SupplementDto> {
    return from(reduceImage(file, LIBRARY_IMAGE)).pipe(switchMap(image => {
      const form = new FormData()
      form.append('image', image)
      return this.api.put<SupplementDto>(`/health/supplements/${id(supplementId)}/image`, form)
    }))
  }
  removeSupplementImage(supplementId: string): Observable<void> { return this.api.delete(`/health/supplements/${id(supplementId)}/image`) }

  /** The journal of the last `days` days and the symptom list (created with the defaults the first time). */
  symptoms(days = 30): Observable<SymptomJournalDto> { return this.api.get<SymptomJournalDto>('/health/symptoms', { days }) }
  createSymptomType(name: string, kind: SymptomKind): Observable<SymptomTypeDto> { return this.api.post<SymptomTypeDto>('/health/symptoms/types', { name, kind }) }
  archiveSymptomType(typeId: string, restore = false): Observable<SymptomTypeDto> {
    return this.api.post<SymptomTypeDto>(`/health/symptoms/types/${id(typeId)}/archive${restore ? '?restore=true' : ''}`, {})
  }
  addSymptom(request: SymptomEntryRequest): Observable<SymptomEntryDto> { return this.api.post<SymptomEntryDto>('/health/symptoms/entries', request) }
  updateSymptom(entryId: string, request: SymptomEntryRequest): Observable<SymptomEntryDto> {
    return this.api.put<SymptomEntryDto>(`/health/symptoms/entries/${id(entryId)}`, request)
  }
  removeSymptom(entryId: string): Observable<void> { return this.api.delete(`/health/symptoms/entries/${id(entryId)}`) }
  checkin(request: CheckinRequest): Observable<SymptomDayDto> { return this.api.post<SymptomDayDto>('/health/symptoms/checkins', request) }

  markers(includeArchived = false): Observable<MarkerListDto> { return this.api.get<MarkerListDto>('/health/markers', { includeArchived }) }
  marker(markerId: string): Observable<MarkerDto> { return this.api.get<MarkerDto>(`/health/markers/${id(markerId)}`) }
  createMarker(request: MarkerRequest): Observable<MarkerDto> { return this.api.post<MarkerDto>('/health/markers', request) }
  updateMarker(markerId: string, request: MarkerRequest): Observable<MarkerDto> { return this.api.put<MarkerDto>(`/health/markers/${id(markerId)}`, request) }
  archiveMarker(markerId: string, restore = false): Observable<MarkerDto> {
    return this.api.post<MarkerDto>(`/health/markers/${id(markerId)}/archive${restore ? '?restore=true' : ''}`, {})
  }
  /** Personal target and frequency of a common marker (ADR 0033). */
  markerSettings(markerId: string, request: MarkerSettingsRequest): Observable<MarkerDto> { return this.api.put<MarkerDto>(`/health/markers/${id(markerId)}/settings`, request) }
  /** Follows a common marker, or stops following it. */
  followMarker(markerId: string, follow: boolean): Observable<MarkerDto> {
    return this.api.post<MarkerDto>(`/health/markers/${id(markerId)}/follow${follow ? '' : '?stop=true'}`, {})
  }
  /** Links an own marker to a catalogue entry: its values move there and it is deleted (ADR 0033). */
  linkMarker(markerId: string, catalogKey: string): Observable<MarkerDto> { return this.api.post<MarkerDto>(`/health/markers/${id(markerId)}/link`, { catalogKey }) }
  analyses(): Observable<AnalysisDto[]> { return this.api.get<AnalysisDto[]>('/health/analyses') }
  analysis(analysisId: string): Observable<AnalysisDto> { return this.api.get<AnalysisDto>(`/health/analyses/${id(analysisId)}`) }
  createAnalysis(request: AnalysisRequest): Observable<AnalysisDto> { return this.api.post<AnalysisDto>('/health/analyses', request) }
  updateAnalysis(analysisId: string, request: AnalysisRequest): Observable<AnalysisDto> { return this.api.put<AnalysisDto>(`/health/analyses/${id(analysisId)}`, request) }
  removeAnalysis(analysisId: string): Observable<void> { return this.api.delete(`/health/analyses/${id(analysisId)}`) }
  /** ADR 0026: the followed genetic variants, the genotype file and the ApoE genotype. */
  genotype(): Observable<GenotypeDto> { return this.api.get<GenotypeDto>('/health/genotype') }
  setGenotypeSource(documentId: string, fileId: string): Observable<GenotypeDto> {
    return this.api.put<GenotypeDto>('/health/genotype/source', { documentId, fileId })
  }
  rereadGenotype(): Observable<GenotypeDto> { return this.api.post<GenotypeDto>('/health/genotype/reread', {}) }
  lookupGenotypes(rsids: string[]): Observable<GenotypeLookupDto[]> { return this.api.post<GenotypeLookupDto[]>('/health/genotype/lookup', { rsids }) }
  createVariant(request: GeneticVariantRequest): Observable<GeneticVariantDto> { return this.api.post<GeneticVariantDto>('/health/genotype/variants', request) }
  updateVariant(variantId: string, request: GeneticVariantRequest): Observable<GeneticVariantDto> {
    return this.api.put<GeneticVariantDto>(`/health/genotype/variants/${id(variantId)}`, request)
  }
  removeVariant(variantId: string): Observable<void> { return this.api.delete(`/health/genotype/variants/${id(variantId)}`) }
  /** The body measures with their values (created with a default list the first time). */
  measures(): Observable<MeasureTypeDto[]> { return this.api.get<MeasureTypeDto[]>('/health/measures') }
  createMeasureType(request: MeasureTypeRequest): Observable<MeasureTypeDto> { return this.api.post<MeasureTypeDto>('/health/measures/types', request) }
  updateMeasureType(typeId: string, request: MeasureTypeRequest): Observable<MeasureTypeDto> {
    return this.api.put<MeasureTypeDto>(`/health/measures/types/${id(typeId)}`, request)
  }
  archiveMeasureType(typeId: string, restore = false): Observable<MeasureTypeDto> {
    return this.api.post<MeasureTypeDto>(`/health/measures/types/${id(typeId)}/archive${restore ? '?restore=true' : ''}`, {})
  }
  addMeasurement(measureTypeId: string, value: number, day: string | null, note: string | null): Observable<MeasureTypeDto> {
    return this.api.post<MeasureTypeDto>('/health/measures/values', { measureTypeId, day, value, note })
  }
  removeMeasurement(measurementId: string): Observable<void> { return this.api.delete(`/health/measures/values/${id(measurementId)}`) }

  documents(type: string | null = null, q = ''): Observable<HealthDocumentDto[]> {
    return this.api.get<HealthDocumentDto[]>('/health/documents', { ...(type ? { type } : {}), ...(q.trim() ? { q: q.trim() } : {}) })
  }
  document(documentId: string): Observable<HealthDocumentDto> { return this.api.get<HealthDocumentDto>(`/health/documents/${id(documentId)}`) }
  createDocument(request: HealthDocumentRequest): Observable<HealthDocumentDto> { return this.api.post<HealthDocumentDto>('/health/documents', request) }
  updateDocument(documentId: string, request: HealthDocumentRequest): Observable<HealthDocumentDto> {
    return this.api.put<HealthDocumentDto>(`/health/documents/${id(documentId)}`, request)
  }
  removeDocument(documentId: string): Observable<void> { return this.api.delete(`/health/documents/${id(documentId)}`) }
  /** Adds a file: a photo is reduced like a receipt photo, any other file is sent as is; the API stores it encrypted. */
  addDocumentFile(documentId: string, file: File, onProgress: UploadProgress = () => {}): Observable<HealthDocumentDto> {
    return from(prepareDocumentFile(file)).pipe(switchMap(upload => {
      const form = new FormData()
      form.append('file', upload, upload.name)
      return this.api.upload<HealthDocumentDto>(`/health/documents/${id(documentId)}/files`, form, onProgress)
    }))
  }
  /** Creates a document with its files in one request: the API keeps all of it or nothing. */
  createDocumentWithFiles(request: HealthDocumentRequest, files: File[], onProgress: UploadProgress = () => {}): Observable<HealthDocumentDto> {
    return from(Promise.all(files.map(prepareDocumentFile))).pipe(switchMap(uploads => {
      const form = new FormData()
      form.append('type', request.type)
      form.append('title', request.title)
      if (request.day) form.append('day', request.day)
      if (request.who) form.append('who', request.who)
      if (request.notes) form.append('notes', request.notes)
      uploads.forEach(upload => form.append('files', upload, upload.name))
      return this.api.upload<HealthDocumentDto>('/health/documents/with-files', form, onProgress)
    }))
  }
  documentFilePath(documentId: string, fileId: string): string { return `/health/documents/${id(documentId)}/files/${id(fileId)}` }
  documentFile(documentId: string, fileId: string): Observable<Blob> { return this.api.getBlob(this.documentFilePath(documentId, fileId)) }
  removeDocumentFile(documentId: string, fileId: string): Observable<HealthDocumentDto> {
    return this.api.delete<HealthDocumentDto>(`/health/documents/${id(documentId)}/files/${id(fileId)}`)
  }

  appointments(): Observable<AppointmentListDto> { return this.api.get<AppointmentListDto>('/health/appointments') }
  createAppointment(request: AppointmentRequest): Observable<AppointmentDto> { return this.api.post<AppointmentDto>('/health/appointments', request) }
  updateAppointment(appointmentId: string, request: AppointmentRequest): Observable<AppointmentDto> {
    return this.api.put<AppointmentDto>(`/health/appointments/${id(appointmentId)}`, request)
  }
  removeAppointment(appointmentId: string): Observable<void> { return this.api.delete(`/health/appointments/${id(appointmentId)}`) }
}

/** Bytes sent out of the request's total, while a document's files are uploaded. */
export type UploadProgress = (sent: number, total: number) => void

/** Photos (JPEG, PNG, WebP or taken by the camera) are reduced; PDF, text, office and archive files are sent as is. */
function prepareDocumentFile(file: File): Promise<File> {
  return file.type.startsWith('image/') ? reduceImage(file, RECEIPT_PHOTO) : Promise.resolve(file)
}
