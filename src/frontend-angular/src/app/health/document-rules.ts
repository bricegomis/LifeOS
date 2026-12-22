import type { AppointmentDto, AppointmentRequest, HealthDocumentFileDto, HealthDocumentType } from './health.models'
import { dateLabel } from './marker-rules.ts'
import { plural } from '../shared/plural.ts'

export const DOCUMENT_TYPES: { code: HealthDocumentType, label: string }[] = [
  { code: 'ordonnance', label: 'Ordonnance' }, { code: 'compte_rendu', label: 'Compte rendu' }, { code: 'resultat', label: 'Résultat d’analyse' },
  { code: 'bilan', label: 'Bilan' }, { code: 'autre', label: 'Autre' },
]

export function documentTypeLabel(code: HealthDocumentType): string { return DOCUMENT_TYPES.find(t => t.code === code)?.label ?? code }

export function sizeLabel(bytes: number): string {
  if (bytes < 1024) return `${bytes} o`
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} Ko`
  return `${(bytes / 1024 / 1024).toFixed(1).replace('.', ',')} Mo`
}

/** Extensions accepted for a document's files, as the API checks them (ADR 0018). */
export const DOCUMENT_EXTENSIONS = ['.jpg', '.jpeg', '.png', '.webp', '.pdf', '.txt', '.csv', '.tsv', '.json', '.zip', '.docx', '.xlsx', '.odt', '.ods', '.doc', '.xls']
export const DOCUMENT_ACCEPT = ['image/jpeg', 'image/png', 'image/webp', ...DOCUMENT_EXTENSIONS].join(',')
export const DOCUMENT_FORMATS = 'photo, PDF, texte (TXT, CSV, TSV, JSON), Word, Excel, OpenDocument ou ZIP'

/** Whether a picked file can be sent: a known extension, or a photo without one. */
export function isAcceptedFile(name: string, type: string): boolean {
  const dot = name.lastIndexOf('.')
  const extension = dot >= 0 ? name.slice(dot).toLowerCase() : ''
  return DOCUMENT_EXTENSIONS.includes(extension) || (!extension && type.startsWith('image/'))
}

export type FileKind = 'image' | 'pdf' | 'text' | 'other'

export function fileKind(contentType: string): FileKind {
  if (contentType === 'application/pdf') return 'pdf'
  if (contentType.startsWith('image/')) return 'image'
  if (contentType.startsWith('text/') || contentType === 'application/json') return 'text'
  return 'other'
}

export function fileIcon(contentType: string): string {
  return { image: 'image', pdf: 'picture_as_pdf', text: 'description', other: 'attach_file' }[fileKind(contentType)]
}

export function fileLabel(f: HealthDocumentFileDto, index: number): string {
  const fallback = { pdf: `Document ${index + 1}.pdf`, image: `Photo ${index + 1}`, text: `Texte ${index + 1}`, other: `Fichier ${index + 1}` }[fileKind(f.contentType)]
  return `${f.originalName ?? fallback} · ${sizeLabel(f.size)}`
}

/** "Lun. 24 nov. 2026 · 9 h 30", without the time when unknown. */
export function appointmentWhen(a: Pick<AppointmentDto, 'day' | 'time'>): string {
  const days = ['Dim.', 'Lun.', 'Mar.', 'Mer.', 'Jeu.', 'Ven.', 'Sam.']
  const weekday = days[new Date(`${a.day}T00:00:00Z`).getUTCDay()]
  return `${weekday} ${dateLabel(a.day)}${a.time ? ` · ${timeLabel(a.time)}` : ''}`
}

export function timeLabel(time: string): string {
  const [h, m] = time.split(':')
  return `${Number(h)} h ${m === '00' ? '' : m}`.trim()
}

/** Days from `today` to `day`: "Aujourd’hui", "Demain", "Dans 5 jours". */
export function inDays(day: string, today: string): string {
  const diff = Math.round((Date.parse(`${day}T00:00:00Z`) - Date.parse(`${today}T00:00:00Z`)) / 86_400_000)
  if (diff === 0) return 'Aujourd’hui'
  if (diff === 1) return 'Demain'
  return diff > 1 ? `Dans ${diff} jours` : `Il y a ${plural(-diff, 'jour')}`
}

export interface AppointmentDraft { day: string, time: string, who: string, reason: string, place: string, notes: string, bookingUrl: string, reportDocumentId: string }

export function appointmentDraftOf(a: AppointmentDto | null, today: string): AppointmentDraft {
  return {
    day: a?.day ?? today, time: a?.time?.slice(0, 5) ?? '', who: a?.who ?? '', reason: a?.reason ?? '', place: a?.place ?? '', notes: a?.notes ?? '',
    bookingUrl: a?.bookingUrl ?? '', reportDocumentId: a?.reportDocumentId ?? '',
  }
}

/** The request, or the message to show. */
export function appointmentRequest(d: AppointmentDraft): AppointmentRequest | string {
  if (!d.who.trim()) return 'Le médecin ou la spécialité est obligatoire.'
  if (!d.day) return 'Le jour est obligatoire.'
  const url = d.bookingUrl.trim()
  if (url && !/^https:\/\/\S+$/i.test(url)) return 'Le lien de prise de rendez-vous commence par https://.'
  const text = (value: string) => value.trim() || null
  return {
    day: d.day, time: d.time ? `${d.time}:00` : null, who: d.who.trim(), reason: text(d.reason), place: text(d.place), notes: text(d.notes),
    bookingUrl: url || null, reportDocumentId: d.reportDocumentId || null,
  }
}
