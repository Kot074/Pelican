import {Pipe, PipeTransform} from '@angular/core';

@Pipe({
  name: "phone",
  standalone: true
})
export class PhonePipe implements PipeTransform {
  transform(phone: string): any {
    return `+7 (${phone.substring(0,3)}) ${phone.substring(3,6)}-${phone.substring(6,8)}-${phone.substring(8,10)}`;
  }
}
