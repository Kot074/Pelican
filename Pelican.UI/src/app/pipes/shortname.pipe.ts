import {Pipe, PipeTransform} from "@angular/core";
import {IMan} from '../interfaces/IMan';

@Pipe({
    name: 'shortname',
    standalone: true,
})
export class ShortnamePipe implements PipeTransform {
    transform(man: IMan | null | undefined) {
        if (!man) return '';
        return `${man.lastName} ${man.name.substring(0, 1)}. ${man.patronymic?.substring(0, 1) || ''}.`;
    }

}
