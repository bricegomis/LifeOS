import type { WritableSignal } from '@angular/core'
import type { MatDialogRef } from '@angular/material/dialog'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'

/** Runs one call of a needs window: busy while it runs, closes with the message, keeps the error visible. */
export async function runAndClose(busy: WritableSignal<boolean>, error: WritableSignal<string>, ref: MatDialogRef<unknown, string>,
  call: () => Observable<unknown>, message: string): Promise<void> {
  if (busy()) return
  busy.set(true)
  error.set('')
  try {
    await firstValueFrom(call())
    ref.close(message)
  } catch (failure) {
    error.set(apiErrorMessage(failure))
    busy.set(false)
  }
}
