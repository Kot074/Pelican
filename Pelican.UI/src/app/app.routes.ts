import { Routes } from '@angular/router';
import {electronicEditionRegister} from './components/common/conference-register';
import {Main} from './components/main/main';
import {Login} from './components/login/login';
import {NotFound} from './components/not-found/not-found';
import {adminGuard, mainGuard} from './components/main/main.guard';
import {Users} from './components/users/users';
import {Files} from './components/files/files';
import {News} from './components/news/news';
import {Banners} from './components/banners/banners';
import {Events} from './components/events/events';
import {Monitoring} from './components/monitoring/monitoring';
import {Tools} from './components/tools/tools';
import {UserEditor} from './components/users/user-editor/user-editor';
import {EventEditor} from './components/events/event-editor/event-editor';
import {BannerEditor} from './components/banners/banner-editor/banner-editor';

const usersChildren: Routes = [
  {path: '', component: UserEditor},
  {path: ':id', component: UserEditor},
]

const eventsChildren: Routes = [
  {path: 'editor/:id', component: EventEditor},
  {path: 'editor', component: EventEditor},
]

const bannersChildren: Routes = [
  {path: 'editor/:id', component: BannerEditor},
  {path: 'editor', component: BannerEditor},
]

const mainChildren: Routes = [
  {
    path: 'conference-reports',
    canActivate: [adminGuard],
    loadComponent: () => import('./components/conference-reports/conference-reports').then(module => module.ConferenceReports),
  },
  {path: 'conference-refunds', canActivate: [adminGuard], loadComponent: () => import('./components/conference-refunds/conference-refunds').then(m => m.ConferenceRefunds)},
  ...['electronic-editions/:conferenceId', 'electronic-editions'].map(path => ({
    path,
    data: {register: electronicEditionRegister},
    loadComponent: () => import('./components/conferences/conferences').then(m => m.Conferences),
  })),
  {path: 'conferences/:conferenceId', loadComponent: () => import('./components/conferences/conferences').then(m => m.Conferences)},
  {path: 'conferences', loadComponent: () => import('./components/conferences/conferences').then(m => m.Conferences)},
  {path: 'consumers', loadComponent: () => import('./components/consumers/consumers').then(module => module.Consumers)},
  {path: 'directory', canActivate: [adminGuard], loadComponent: () => import('./components/directory/directory').then(m => m.Directory)},
  {path: 'tools', component: Tools},
  {path: 'users', component: Users, children: usersChildren},
  {path: 'events', component: Events, children: eventsChildren},
  {path: 'banners', component: Banners, children: bannersChildren},
  {path: 'monitoring', component: Monitoring},
  {
    path: 'templates',
    canActivate: [adminGuard],
    loadComponent: () => import('./components/templates/templates').then(module => module.Templates),
  },
  {
    path: 'email-settings',
    canActivate: [adminGuard],
    loadComponent: () => import('./components/email-settings/email-settings').then(module => module.EmailSettings),
  },
  {path: 'news', component: News},
  {path: 'files', component: Files},
]

export const routes: Routes = [
  { path: "", component: Main, canActivate: [mainGuard], children: mainChildren },
  { path: "login", component: Login },
  { path: "**", component: NotFound }
];
