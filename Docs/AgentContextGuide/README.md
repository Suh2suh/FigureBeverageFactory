# FBF Agent Context Guide

이 폴더는 일반 사용자가 FBF Agent Context 구조와 역할을 이해하기 위한 안내 문서입니다.

이 문서들은 Agent 실행 지침이 아닙니다. Agent의 기본 로딩 대상은 Repository의 `AGENTS.md`, 역할 문서, 그리고 `ForAgent/` 아래에서 선택된 현재 Skill입니다.

## 문서 안내

- `Shared.txt`: Design Agent와 Implementation Agent가 공유하는 구조
- `Design.txt`: Design Agent 역할과 로딩 대상
- `Implementation.txt`: Implementation Agent 역할과 로딩 대상
- `SkillVersioning.txt`: 기능별 Current/History 구조와 버전 관리
- `ForAgent/Skills/Active.md`: 현재 세션에서 선택할 Skill manifest

## 현재 사용자 결정

- 사용자용 안내 문서는 `Docs/AgentContextGuide/`로 분리합니다.
- 최신 Skill만 기본 로딩하고, 이전 버전은 History로 보존합니다.
- 답변 형식은 `ForAgent/Skills/Shared/AnswerFormat/Current.md`를 따릅니다.
- Skill은 `ForAgent/Skills/Active.md`에 등록된 현재 파일만 선택적으로 읽습니다.
