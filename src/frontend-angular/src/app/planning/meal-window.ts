import { inject, Injectable } from '@angular/core'
import { MatDialog } from '@angular/material/dialog'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom } from 'rxjs'
import { openMealDialog } from './meal-dialog.component'
import { PlanningApiService } from './planning-api.service'

/** The window of a planned meal opened from another page (`MEAL_WINDOW`), read again so it shows its latest content. */
@Injectable({ providedIn: 'root' })
export class MealWindowService {
  private readonly api = inject(PlanningApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)

  /** True when the meal changed, or is no longer there. */
  async open(id: string, date: string): Promise<boolean> {
    const [meals, profiles] = await Promise.all([firstValueFrom(this.api.meals(date, date)), firstValueFrom(this.api.profiles())])
    const meal = meals.find(m => m.id === id)
    if (!meal) {
      this.snack.open('Ce repas a été déplacé ou supprimé', undefined, { duration: 4000 })
      return true
    }
    const result = await firstValueFrom(openMealDialog(this.dialog, { meal, date, moment: meal.moment, profiles, draggable: false }).afterClosed())
    if (result) this.snack.open(result.message, undefined, { duration: 3000 })
    return !!result
  }
}
