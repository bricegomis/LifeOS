import { inject, Injectable } from '@angular/core'
import { from, map, Observable, switchMap } from 'rxjs'
import type { MemberProfileDto } from '@/app/core/api/api.models'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type {
  FoodDto, FoodRequest, PriceRequest, ProductDto, ProductRequest, ReceiptDto, StoreDto, StoreRequest, UpdateReceiptRequest,
} from './food.models'
import { LIBRARY_IMAGE, RECEIPT_PHOTO, reduceImage } from '@/app/shared/image-reduction'

const id = (value: string) => encodeURIComponent(value)

/** Every HTTP call of the foods, products, stores and receipts screens. */
@Injectable({ providedIn: 'root' })
export class FoodApiService {
  private readonly api = inject(LifeosApiService)

  /** Household profiles, who give the reviews. */
  profiles(): Observable<MemberProfileDto[]> {
    return this.api.get<{ memberProfiles: MemberProfileDto[] }>('/households/members').pipe(map(response => response.memberProfiles))
  }

  foods(): Observable<FoodDto[]> { return this.api.get<FoodDto[]>('/food/foods') }
  food(foodId: string): Observable<FoodDto> { return this.api.get<FoodDto>(`/food/foods/${id(foodId)}`) }
  createFood(request: FoodRequest): Observable<FoodDto> { return this.api.post<FoodDto>('/food/foods', request) }
  updateFood(foodId: string, request: FoodRequest): Observable<FoodDto> { return this.api.put<FoodDto>(`/food/foods/${id(foodId)}`, request) }
  archiveFood(foodId: string): Observable<void> { return this.api.delete(`/food/foods/${id(foodId)}`) }

  /** Reduces the picture, then uploads it to `/food/{kind}/{id}/image`; returns the updated food or recipe. */
  uploadImage<T>(kind: 'foods' | 'recipes', targetId: string, file: File): Observable<T> {
    return from(reduceImage(file, LIBRARY_IMAGE)).pipe(switchMap(image => {
      const form = new FormData()
      form.append('image', image)
      return this.api.put<T>(`/food/${kind}/${id(targetId)}/image`, form)
    }))
  }
  removeImage(kind: 'foods' | 'recipes', targetId: string): Observable<void> { return this.api.delete(`/food/${kind}/${id(targetId)}/image`) }

  stores(): Observable<StoreDto[]> { return this.api.get<StoreDto[]>('/food/stores') }
  createStore(request: StoreRequest): Observable<StoreDto> { return this.api.post<StoreDto>('/food/stores', request) }
  updateStore(storeId: string, request: StoreRequest): Observable<StoreDto> { return this.api.put<StoreDto>(`/food/stores/${id(storeId)}`, request) }
  deleteStore(storeId: string): Observable<void> { return this.api.delete(`/food/stores/${id(storeId)}`) }

  products(foodId?: string): Observable<ProductDto[]> { return this.api.get<ProductDto[]>('/food/products', { foodId }) }
  createProduct(request: ProductRequest): Observable<ProductDto> { return this.api.post<ProductDto>('/food/products', request) }
  updateProduct(productId: string, request: ProductRequest): Observable<ProductDto> { return this.api.put<ProductDto>(`/food/products/${id(productId)}`, request) }
  /** Marks the product, bought in this store, as the food's usual one (ADR 0047); a null store clears the mark. */
  setUsualProduct(productId: string, storeId: string | null): Observable<ProductDto> {
    const path = `/food/products/${id(productId)}/usual`
    return storeId ? this.api.put<ProductDto>(path, { storeId }) : this.api.delete<ProductDto>(path)
  }
  archiveProduct(productId: string): Observable<void> { return this.api.delete(`/food/products/${id(productId)}`) }
  recordPrice(productId: string, request: PriceRequest): Observable<ProductDto> {
    return this.api.post<ProductDto>(`/food/products/${id(productId)}/prices`, request)
  }
  removePrice(productId: string, priceId: string): Observable<ProductDto> {
    return this.api.delete<ProductDto>(`/food/products/${id(productId)}/prices/${id(priceId)}`)
  }

  receipts(): Observable<ReceiptDto[]> { return this.api.get<ReceiptDto[]>('/food/receipts') }
  /** Reduces the photo (readable, a few hundred KB), then stores it as a pending receipt. */
  uploadReceipt(photo: File, storeId: string | null, purchaseDate: string | null): Observable<ReceiptDto> {
    return from(reduceImage(photo, RECEIPT_PHOTO)).pipe(switchMap(reduced => {
      const form = new FormData()
      form.append('photo', reduced)
      if (storeId) form.append('storeId', storeId)
      if (purchaseDate) form.append('purchaseDate', purchaseDate)
      return this.api.post<ReceiptDto>('/food/receipts', form)
    }))
  }
  updateReceipt(receiptId: string, request: UpdateReceiptRequest): Observable<ReceiptDto> {
    return this.api.put<ReceiptDto>(`/food/receipts/${id(receiptId)}`, request)
  }
}
