import { HTTP_INTERCEPTORS, HttpClientModule } from '@angular/common/http';
import { NgModule, provideBrowserGlobalErrorListeners } from '@angular/core';
import { BrowserModule } from '@angular/platform-browser';
import { AppRoutingModule } from './app-routing-module';
import { App } from './app';
import { FindProjects } from './pages/find-projects/find-projects';
import { Overview } from './pages/overview/overview';
import { SkillExchange } from './pages/skill-exchange/skill-exchange';
import { ProjectMatches } from './pages/project-matches/project-matches';
import { Messages } from './pages/messages/messages';
import { Profile } from './pages/profile/profile';
import { Sidebar } from './components/sidebar/sidebar';
import { Welcome } from './pages/welcome/welcome';
import { Login } from './pages/login/login';
import { Register } from './pages/register/register';
import { ReactiveFormsModule } from '@angular/forms';
import { SessionInterceptor } from './interceptors/session.interceptor';

@NgModule({
  declarations: [
    App,
    FindProjects,
    Overview,
    SkillExchange,
    ProjectMatches,
    Messages,
    Profile,
    Sidebar,
    Welcome,
    Login,
    Register
  ],
  imports: [
    BrowserModule, HttpClientModule,
    AppRoutingModule, ReactiveFormsModule
  ],
  providers: [
    provideBrowserGlobalErrorListeners(),
    { provide: HTTP_INTERCEPTORS, useClass: SessionInterceptor, multi: true }
  ],
  bootstrap: [App]
})
export class AppModule { }
